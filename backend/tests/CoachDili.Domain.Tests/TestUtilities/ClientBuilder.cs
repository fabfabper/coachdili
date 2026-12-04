using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using Shouldly;

namespace CoachDili.Domain.Tests.TestUtilities;

internal sealed class ClientBuilder
{
    public static readonly DateOnly Today = new(2026, 12, 4);

    private string? _email = "anna.muster@example.com";
    private bool _archived;
    private Guid? _userId;

    public ClientBuilder WithEmail(string? email)
    {
        _email = email;
        return this;
    }

    public ClientBuilder Archived()
    {
        _archived = true;
        return this;
    }

    public ClientBuilder LinkedTo(Guid userId)
    {
        _userId = userId;
        return this;
    }

    public Client Build()
    {
        var client = Client.Create("Anna", "Muster", _email, "+41791234567", new DateOnly(1990, 5, 17), Language.De, "Knee", Today).Value;

        if (_userId is { } userId)
        {
            client.LinkUser(userId).IsSuccess.ShouldBeTrue();
        }

        if (_archived)
        {
            client.Archive().IsSuccess.ShouldBeTrue();
        }

        client.ClearDomainEvents();
        return client;
    }
}
