using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Infrastructure.Identity;
using CoachDili.Infrastructure.Persistence;
using CoachDili.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        return services.AddPersistence(configuration);
    }

    /// <summary>Applies pending EF Core migrations. Used in Development; production uses a migration bundle.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(cancellationToken);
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
