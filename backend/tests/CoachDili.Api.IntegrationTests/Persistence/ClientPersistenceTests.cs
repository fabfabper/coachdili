using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Persistence;

public sealed class ClientPersistenceTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly DateOnly _today = new(2026, 12, 4);

    [Fact]
    public async Task SaveChanges_RoundTripsAllFields()
    {
        var client = NewClient("Anna.Muster@Example.com");
        client.Archive();
        await SaveAsync(client);

        await using var scope = Factory.Services.CreateAsyncScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Clients
            .AsNoTracking()
            .SingleAsync(c => c.Id == client.Id, CancellationToken);

        loaded.FirstName.ShouldBe("Anna");
        loaded.LastName.ShouldBe("Muster");
        loaded.Email.ShouldBe("anna.muster@example.com");
        loaded.Phone.ShouldBe("+41791234567");
        loaded.DateOfBirth.ShouldBe(new DateOnly(1990, 5, 17));
        loaded.PreferredLanguage.ShouldBe(Language.En);
        loaded.TrainerNotes.ShouldBe("Knee");
        loaded.Status.ShouldBe(ClientStatus.Archived);
        loaded.CreatedAt.ShouldNotBe(default);
    }

    [Fact]
    public async Task SaveChanges_DuplicateEmail_ViolatesUniqueIndex()
    {
        await SaveAsync(NewClient("anna@example.com"));

        await Should.ThrowAsync<DbUpdateException>(SaveAsync(NewClient("ANNA@example.com")));
    }

    [Fact]
    public async Task SaveChanges_UnknownUserId_ViolatesForeignKey()
    {
        var client = NewClient("anna@example.com");
        client.Invite(Guid.NewGuid(), DateTimeOffset.UtcNow);

        await Should.ThrowAsync<DbUpdateException>(SaveAsync(client));
    }

    private static Client NewClient(string email) =>
        Client.Create("Anna", "Muster", email, "+41791234567", new DateOnly(1990, 5, 17), Language.En, "Knee", _today).Value;

    private async Task SaveAsync(Client client)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Clients.Add(client);
        await db.SaveChangesAsync(CancellationToken);
    }
}
