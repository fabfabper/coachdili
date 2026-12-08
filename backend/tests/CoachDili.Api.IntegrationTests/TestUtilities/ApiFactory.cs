using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities.Email;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Infrastructure;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Jobs;
using CoachDili.Infrastructure.Outbox;
using CoachDili.Infrastructure.Payments;
using CoachDili.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;
using Respawn;
using Respawn.Graph;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(CoachDili.Api.IntegrationTests.TestUtilities.ApiFactory))]
// All tests share one database that is reset before each test, so they must not run concurrently.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace CoachDili.Api.IntegrationTests.TestUtilities;

/// <summary>
/// One PostgreSQL container and one API host per test run. The schema is migrated once;
/// <see cref="ResetDatabaseAsync"/> deletes all data between tests.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>The <c>Stripe:WebhookSecret</c> of the test host; sign test webhooks with it.</summary>
    public const string StripeWebhookSecret = "whsec_test_secret";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();
    private Respawner? _respawner;

    public string ConnectionString => _postgres.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        await MigrateAsync();

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = [Schemas.App, Schemas.Identity],
            TablesToIgnore =
            [
                new Table(Schemas.App, Schemas.MigrationsHistoryTable),
                // Infrastructure state, not test data: the key ring is cached in memory anyway.
                new Table(Schemas.Identity, "data_protection_keys"),
                // Reference data seeded on startup by IdentitySeeder.
                new Table(Schemas.Identity, "roles"),
            ],
        });
    }

    // Migrate before the host starts: Data Protection loads its key ring from the database on startup.
    private async Task MigrateAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        options.UseCoachDiliNpgsql(ConnectionString);
        await using var db = new AppDbContext(options.Options, Substitute.For<IDomainEventDispatcher>());
        await db.Database.MigrateAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner!.ResetAsync(connection);

        // The settings row is reference data that every request may need: recreate it with the defaults.
        await Services.SeedDatabaseAsync();
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISettingsProvider>().InvalidateAsync(CancellationToken.None);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // Added last, so it wins over appsettings.{Environment}.json (some tests run the host as Development).
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(
            [
                new("ConnectionStrings:Database", ConnectionString),
                // All test requests share one client IP; rate-limit tests use their own host with a low limit.
                new("RateLimiting:AuthPermitLimit", "10000"),
                new("App:BaseUrl", "https://coachdili.test"),
                new("Email:FromAddress", "noreply@test.local"),
                new("Smtp:Host", "localhost"),
                new("Stripe:WebhookSecret", StripeWebhookSecret),
                // No real Stripe calls in tests (docs/payments.md §9).
                new("Stripe:UseFakeGateway", "true"),
            ]));
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEndpointGroup, TestEndpoints>();
            services.AddSingleton<IEmailTemplate<TestEmail>, TestEmailTemplate>();
            // Tests drive the outbox deterministically through OutboxProcessor.ProcessOnceAsync.
            services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(OutboxBackgroundService)));
            services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(StripeInboxBackgroundService)));
            services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(HoldExpiryBackgroundService)));
        });
    }
}
