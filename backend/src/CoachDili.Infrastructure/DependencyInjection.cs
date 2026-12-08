using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Identity;
using CoachDili.Infrastructure.Jobs;
using CoachDili.Infrastructure.Outbox;
using CoachDili.Infrastructure.Payments;
using CoachDili.Infrastructure.Payments.Fake;
using CoachDili.Infrastructure.Persistence;
using CoachDili.Infrastructure.Persistence.Interceptors;
using CoachDili.Infrastructure.Persistence.Seeding;
using CoachDili.Infrastructure.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using StripeClient = Stripe.StripeClient;
using StripeClientOptions = Stripe.StripeClientOptions;

namespace CoachDili.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<ISignInService, SignInService>();

        return services
            .AddPersistence(configuration)
            .AddIdentityServices()
            .AddEmail()
            .AddPayments()
            .AddSettings();
    }

    /// <summary>Applies pending EF Core migrations. Used in Development; production uses a migration bundle.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(cancellationToken);
    }

    /// <summary>
    /// Ensures roles, the trainer account (docs/auth.md §5), the practice settings and the weekly availability rows exist.
    /// Runs on every startup; idempotent.
    /// </summary>
    public static async Task SeedDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<SettingsSeeder>().SeedAsync(cancellationToken);
    }

    private static IServiceCollection AddPayments(this IServiceCollection services)
    {
        services.AddOptions<StripeOptions>()
            .BindConfiguration(StripeOptions.SectionName)
            .Validate<IHostEnvironment>(
                (options, environment) => !(options.UseFakeGateway && environment.IsProduction()),
                "Stripe:UseFakeGateway must not be enabled in Production.")
            .ValidateOnStart();

        // Without a key the client is still created; StripePaymentGateway refuses to call Stripe (ProviderUnavailable).
        services.AddSingleton(serviceProvider => new StripeClient(new StripeClientOptions
        {
            ApiKey = serviceProvider.GetRequiredService<IOptions<StripeOptions>>().Value.SecretKey is { Length: > 0 } key ? key : "sk_not_configured",
        }));
        services.AddScoped<StripePaymentGateway>();
        services.AddSingleton<FakePaymentGateway>();
        services.AddScoped<IPaymentGateway>(serviceProvider =>
            serviceProvider.GetRequiredService<IOptions<StripeOptions>>().Value.UseFakeGateway
                ? serviceProvider.GetRequiredService<FakePaymentGateway>()
                : serviceProvider.GetRequiredService<StripePaymentGateway>());

        services.AddScoped<StripeWebhookInbox>();
        services.AddScoped<IStripeWebhookInbox>(serviceProvider => serviceProvider.GetRequiredService<StripeWebhookInbox>());
        services.AddScoped<StripeEventProcessor>();
        services.AddHostedService<StripeInboxBackgroundService>();

        services.AddScoped<HoldExpiryJob>();
        services.AddHostedService<HoldExpiryBackgroundService>();

        return services;
    }

    private static IServiceCollection AddSettings(this IServiceCollection services)
    {
        services.AddHybridCache();
        services.AddScoped<ISettingsProvider, CachedSettingsProvider>();
        services.AddScoped<ICurrencyUsage, CurrencyUsage>();
        services.AddScoped<SettingsSeeder>();
        return services;
    }

    private static IServiceCollection AddEmail(this IServiceCollection services)
    {
        services.AddOptions<AppOptions>().BindConfiguration(AppOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<SmtpOptions>().BindConfiguration(SmtpOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<OutboxOptions>().BindConfiguration(OutboxOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();

        services.AddScoped<IEmailSender, OutboxEmailSender>();
        services.AddSingleton<IEmailTransport, SmtpEmailTransport>();
        services.AddScoped<OutboxProcessor>();
        services.AddHostedService<OutboxBackgroundService>();

        var templates = typeof(DependencyInjection).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEmailTemplate<>))
                .Select(i => (Service: i, Implementation: t)));
        foreach (var (service, implementation) in templates)
        {
            services.AddSingleton(service, implementation);
        }

        return services;
    }

    // Identity options per docs/auth.md §1. Authentication schemes and cookies are configured by the Api.
    private static IServiceCollection AddIdentityServices(this IServiceCollection services)
    {
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;
                // Length only, no composition rules (NIST 800-63B).
                options.Password.RequiredLength = 10;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireDigit = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Tokens.EmailConfirmationTokenProvider = InvitationTokenProvider.ProviderName;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddTokenProvider<InvitationTokenProvider>(InvitationTokenProvider.ProviderName);

        // Archived clients and password changes sign other sessions out within this interval.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(5));

        services.AddOptions<SeedOptions>().BindConfiguration(SeedOptions.SectionName);
        services.AddScoped<IdentitySeeder>();

        return services;
    }

    private static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        // Read lazily so configuration added later (e.g. by tests) is honoured.
        services.AddOptions<DatabaseOptions>()
            .Configure(options => options.ConnectionString = configuration.GetConnectionString("Database") ?? string.Empty)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<AuditingInterceptor>();

        services.AddDbContext<AppDbContext>((serviceProvider, options) => options
            .UseCoachDiliNpgsql(serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString)
            .AddInterceptors(serviceProvider.GetRequiredService<AuditingInterceptor>()));

        services.AddScoped<IAppDbContext>(serviceProvider => serviceProvider.GetRequiredService<AppDbContext>());

        services.AddDataProtection()
            .SetApplicationName("CoachDili")
            .PersistKeysToDbContext<AppDbContext>();

        return services;
    }
}
