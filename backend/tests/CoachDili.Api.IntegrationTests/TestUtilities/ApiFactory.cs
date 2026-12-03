using CoachDili.Api.Infrastructure;
using CoachDili.Infrastructure;
using CoachDili.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Respawn;
using Respawn.Graph;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(CoachDili.Api.IntegrationTests.TestUtilities.ApiFactory))]

namespace CoachDili.Api.IntegrationTests.TestUtilities;

/// <summary>
/// One PostgreSQL container and one API host per test run. The schema is migrated once;
/// <see cref="ResetDatabaseAsync"/> deletes all data between tests.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();
    private Respawner? _respawner;

    public string ConnectionString => _postgres.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        await Services.MigrateDatabaseAsync();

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
            ],
        });
    }

    public async Task ResetDatabaseAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner!.ResetAsync(connection);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", ConnectionString);
        builder.ConfigureTestServices(services => services.AddSingleton<IEndpointGroup, TestEndpoints>());
    }
}
