using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Clients.Events;
using CoachDili.Domain.Common;
using CoachDili.Domain.Tests.TestUtilities;
using Shouldly;

namespace CoachDili.Domain.Tests.Clients;

public sealed class ClientTests
{
    private static readonly DateOnly _today = ClientBuilder.Today;

    [Fact]
    public void Create_ValidInput_IsActiveAndNormalized()
    {
        var client = Client.Create(
            "  Anna ", " Muster ", " Anna.Muster@Example.COM ", " +41 79 123 45 67 ", new DateOnly(1990, 5, 17), Language.En, "  Knee  ", _today).Value;

        client.Id.Value.ShouldNotBe(Guid.Empty);
        client.FirstName.ShouldBe("Anna");
        client.LastName.ShouldBe("Muster");
        client.Email.ShouldBe("anna.muster@example.com");
        client.Phone.ShouldBe("+41 79 123 45 67");
        client.DateOfBirth.ShouldBe(new DateOnly(1990, 5, 17));
        client.PreferredLanguage.ShouldBe(Language.En);
        client.TrainerNotes.ShouldBe("Knee");
        client.Status.ShouldBe(ClientStatus.Active);
        client.UserId.ShouldBeNull();
        client.InvitationStatus.ShouldBe(InvitationStatus.NotInvited);
        client.InvitedAt.ShouldBeNull();
        client.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Create_OptionalFieldsBlank_StoresNull()
    {
        var client = Client.Create("Anna", "Muster", "a@b.ch", "  ", null, Language.De, " ", _today).Value;

        client.Phone.ShouldBeNull();
        client.DateOfBirth.ShouldBeNull();
        client.TrainerNotes.ShouldBeNull();
    }

    [Theory]
    [InlineData("", "Muster", "a@b.ch", null, "firstName", ClientErrors.FirstNameRequired)]
    [InlineData("Anna", " ", "a@b.ch", null, "lastName", ClientErrors.LastNameRequired)]
    [InlineData("Anna", "Muster", "", null, "email", "Email.Required")]
    [InlineData("Anna", "Muster", "no-email", null, "email", "Email.Invalid")]
    [InlineData("Anna", "Muster", "a@b.ch", "abc", "phone", ClientErrors.PhoneInvalid)]
    [InlineData("Anna", "Muster", "a@b.ch", "1234", "phone", ClientErrors.PhoneInvalid)]
    [InlineData("Anna", "Muster", "a@b.ch", "+1234567890123456", "phone", ClientErrors.PhoneInvalid)]
    [InlineData("Anna", "Muster", "a@b.ch", "41+79", "phone", ClientErrors.PhoneInvalid)]
    public void Create_InvalidInput_ReportsTheField(
        string firstName, string lastName, string email, string? phone, string field, string code)
    {
        var result = Client.Create(firstName, lastName, email, phone, null, Language.De, null, _today);

        var errors = result.Error.ShouldBeOfType<ValidationError>().Errors;
        errors.Keys.ShouldBe([field]);
        errors[field].ShouldBe([code]);
    }

    [Theory]
    [InlineData("+41791234567")]
    [InlineData("079 123 45 67")]
    [InlineData("+41 (0)79-123/45 67")]
    public void Create_CommonPhoneFormats_AreAccepted(string phone) =>
        Client.Create("Anna", "Muster", "a@b.ch", phone, null, Language.De, null, _today).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Create_TooLongValues_AreRejected()
    {
        Client.Create(new string('a', 100), new string('b', 100), "a@b.ch", null, null, Language.De, new string('n', 4000), _today)
            .IsSuccess.ShouldBeTrue();

        var result = Client.Create(new string('a', 101), new string('b', 101), "a@b.ch", null, null, Language.De, new string('n', 4001), _today);

        var errors = result.Error.ShouldBeOfType<ValidationError>().Errors;
        errors["firstName"].ShouldBe([ClientErrors.FirstNameTooLong]);
        errors["lastName"].ShouldBe([ClientErrors.LastNameTooLong]);
        errors["trainerNotes"].ShouldBe([ClientErrors.TrainerNotesTooLong]);
    }

    [Theory]
    [InlineData(2026, 12, 4, true)]
    [InlineData(1900, 1, 1, true)]
    [InlineData(2026, 12, 5, false)]
    [InlineData(1899, 12, 31, false)]
    public void Create_DateOfBirth_MustBeBetween1900AndToday(int year, int month, int day, bool valid)
    {
        var result = Client.Create("Anna", "Muster", "a@b.ch", null, new DateOnly(year, month, day), Language.De, null, _today);

        result.IsSuccess.ShouldBe(valid);
        if (!valid)
        {
            result.Error.ShouldBeOfType<ValidationError>().Errors["dateOfBirth"].ShouldBe([ClientErrors.DateOfBirthInvalid]);
        }
    }

    [Fact]
    public void Update_ValidInput_ReplacesAllDetails()
    {
        var client = new ClientBuilder().Build();

        client.Update("Bea", "Beispiel", "anna.muster@example.com", null, null, Language.En, null, _today).IsSuccess.ShouldBeTrue();

        client.FirstName.ShouldBe("Bea");
        client.LastName.ShouldBe("Beispiel");
        client.Phone.ShouldBeNull();
        client.DateOfBirth.ShouldBeNull();
        client.PreferredLanguage.ShouldBe(Language.En);
        client.TrainerNotes.ShouldBeNull();
        client.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Update_InvalidInput_LeavesClientUnchanged()
    {
        var client = new ClientBuilder().Build();

        var result = client.Update("", "Muster", "x@y.ch", null, null, Language.En, null, _today);

        result.Error.ShouldBeOfType<ValidationError>().Errors.Keys.ShouldBe(["firstName"]);
        client.FirstName.ShouldBe("Anna");
        client.Email.ShouldBe("anna.muster@example.com");
        client.PreferredLanguage.ShouldBe(Language.De);
    }

    [Fact]
    public void UpdateProfile_ChangesOnlyPhoneAndLanguage()
    {
        var client = new ClientBuilder().Build();

        client.UpdateProfile(" 079 999 88 77 ", Language.En).IsSuccess.ShouldBeTrue();

        client.Phone.ShouldBe("079 999 88 77");
        client.PreferredLanguage.ShouldBe(Language.En);
        client.FirstName.ShouldBe("Anna");
        client.TrainerNotes.ShouldBe("Knee");
    }

    [Fact]
    public void UpdateProfile_InvalidPhone_IsRejected()
    {
        var client = new ClientBuilder().Build();

        var result = client.UpdateProfile("call me", Language.En);

        result.Error.ShouldBeOfType<ValidationError>().Errors["phone"].ShouldBe([ClientErrors.PhoneInvalid]);
        client.PreferredLanguage.ShouldBe(Language.De);
    }

    [Fact]
    public void Archive_ActiveClient_ArchivesAndRaisesEvent()
    {
        var userId = Guid.NewGuid();
        var client = new ClientBuilder().Invited(userId).Build();

        client.Archive().IsSuccess.ShouldBeTrue();

        client.Status.ShouldBe(ClientStatus.Archived);
        client.IsArchived.ShouldBeTrue();
        client.DomainEvents.ShouldBe([new ClientArchived(client.Id, userId)]);
    }

    [Fact]
    public void Archive_AlreadyArchived_Fails()
    {
        var client = new ClientBuilder().Archived().Build();

        client.Archive().Error.ShouldBe(ClientErrors.AlreadyArchived);
        client.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Reactivate_ArchivedClient_ActivatesAndRaisesEvent()
    {
        var client = new ClientBuilder().Archived().Build();

        client.Reactivate().IsSuccess.ShouldBeTrue();

        client.Status.ShouldBe(ClientStatus.Active);
        client.DomainEvents.ShouldBe([new ClientReactivated(client.Id, null)]);
    }

    [Fact]
    public void Reactivate_ActiveClient_Fails() =>
        new ClientBuilder().Build().Reactivate().Error.ShouldBe(ClientErrors.NotArchived);

    [Fact]
    public void Invite_NotInvitedClient_SetsUserAndPendingStatus()
    {
        var client = new ClientBuilder().Build();
        var userId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

        client.Invite(userId, now).IsSuccess.ShouldBeTrue();

        client.UserId.ShouldBe(userId);
        client.InvitationStatus.ShouldBe(InvitationStatus.Pending);
        client.InvitedAt.ShouldBe(now);
    }

    [Fact]
    public void Invite_PendingInvitation_CanBeResent()
    {
        var userId = Guid.NewGuid();
        var client = new ClientBuilder().Invited(userId).Build();
        var later = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        client.Invite(userId, later).IsSuccess.ShouldBeTrue();

        client.InvitedAt.ShouldBe(later);
        client.InvitationStatus.ShouldBe(InvitationStatus.Pending);
    }

    [Fact]
    public void Invite_AnotherUser_Fails()
    {
        var userId = Guid.NewGuid();
        var client = new ClientBuilder().Invited(userId).Build();

        client.Invite(Guid.NewGuid(), DateTimeOffset.UnixEpoch).Error.ShouldBe(ClientErrors.AlreadyLinkedToAnotherUser);
        client.UserId.ShouldBe(userId);
    }

    [Fact]
    public void Invite_AcceptedInvitation_Fails()
    {
        var userId = Guid.NewGuid();
        var client = new ClientBuilder().WithAcceptedInvitation(userId).Build();

        client.CanBeInvited().Error.ShouldBe(ClientErrors.InvitationAlreadyAccepted);
        client.Invite(userId, DateTimeOffset.UnixEpoch).Error.ShouldBe(ClientErrors.InvitationAlreadyAccepted);
    }

    [Fact]
    public void Invite_ArchivedClient_Fails()
    {
        var client = new ClientBuilder().Archived().Build();

        client.CanBeInvited().Error.ShouldBe(ClientErrors.Archived);
        client.Invite(Guid.NewGuid(), DateTimeOffset.UnixEpoch).Error.ShouldBe(ClientErrors.Archived);
    }

    [Fact]
    public void AcceptInvitation_Pending_BecomesAccepted()
    {
        var client = new ClientBuilder().Invited(Guid.NewGuid()).Build();

        client.AcceptInvitation().IsSuccess.ShouldBeTrue();

        client.InvitationStatus.ShouldBe(InvitationStatus.Accepted);
    }

    [Fact]
    public void AcceptInvitation_NotPending_Fails()
    {
        new ClientBuilder().Build().AcceptInvitation().Error.ShouldBe(ClientErrors.InvitationNotPending);
        new ClientBuilder().WithAcceptedInvitation(Guid.NewGuid()).Build().AcceptInvitation().Error.ShouldBe(ClientErrors.InvitationNotPending);
    }

    [Fact]
    public void AcceptInvitation_ArchivedClient_Fails() =>
        new ClientBuilder().Invited(Guid.NewGuid()).Archived().Build().AcceptInvitation().Error.ShouldBe(ClientErrors.Archived);
}
