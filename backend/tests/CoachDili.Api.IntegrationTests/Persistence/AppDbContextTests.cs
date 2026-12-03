using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Persistence;

public sealed class AppDbContextTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Migrations_AreAppliedAndMatchTheModel()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        (await db.Database.GetPendingMigrationsAsync(CancellationToken)).ShouldBeEmpty();
        db.Database.HasPendingModelChanges().ShouldBeFalse("the model changed without a migration — run `dotnet ef migrations add`");
    }

    [Fact]
    public async Task IdentityTables_LiveInIdentitySchemaWithSnakeCaseNames()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var tables = await db.Database
            .SqlQueryRaw<string>("SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema = 'identity'")
            .ToListAsync(CancellationToken);
        var userColumns = await db.Database
            .SqlQueryRaw<string>("SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_schema = 'identity' AND table_name = 'users'")
            .ToListAsync(CancellationToken);

        tables.ShouldBe(
            ["users", "roles", "user_roles", "user_claims", "user_logins", "user_tokens", "role_claims", "data_protection_keys"],
            ignoreOrder: true);
        userColumns.ShouldContain("normalized_email");
    }

    [Fact]
    public async Task MigrationsHistory_LivesInAppSchema()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var historyTables = await db.Database
            .SqlQueryRaw<string>("SELECT table_schema || '.' || table_name AS \"Value\" FROM information_schema.tables WHERE table_name = '__ef_migrations_history'")
            .ToListAsync(CancellationToken);

        historyTables.ShouldBe(["app.__ef_migrations_history"]);
    }

    [Fact]
    public async Task DataProtection_PersistsKeysInDatabase()
    {
        var protector = Factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");

        protector.Unprotect(protector.Protect("payload")).ShouldBe("payload");

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.DataProtectionKeys.CountAsync(CancellationToken)).ShouldBeGreaterThan(0);
    }
}
