using System.Net;
using System.Net.Http.Json;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Domain.Packages;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Appointments;

public sealed class AppointmentNotificationTests(ApiFactory factory) : SchedulingTestBase(factory)
{
    private const string _trainerEmail = "info@dili.test";

    private readonly DateOnly _day = Today().AddDays(7);

    [Fact]
    public async Task ClientBooks_ConfirmsToTheClientAndTellsTheTrainer()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        await BookAsync(me, package, "09:00");

        var emails = await QueuedEmailsAsync();
        emails.Count.ShouldBe(2);
        var confirmation = emails.Single(e => e.To == client.Email);
        confirmation.Subject.ShouldBe("Dein Termin ist gebucht");
        confirmation.TextBody.ShouldContain($"{Weekday(_day)}, {_day.Day}. ");
        confirmation.TextBody.ShouldContain("09:00–10:00");
        confirmation.TextBody.ShouldContain("https://coachdili.test/client/appointments");
        var notice = emails.Single(e => e.To == _trainerEmail);
        notice.Subject.ShouldBe("Neue Buchung: Anna Muster");
    }

    [Fact]
    public async Task ClientBooks_TrainerNotificationsOff_OnlyTheClientIsEmailed()
    {
        await SetUpPracticeAsync(notifyTrainer: false);
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        await BookAsync(me, package, "09:00");

        (await QueuedEmailsAsync()).ShouldHaveSingleItem().To.ShouldBe(client.Email);
    }

    [Fact]
    public async Task ClientInEnglish_GetsEnglishEmails()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync(language: Language.En);
        var me = await SignInAsClientAsync(client.Id.Value);

        await BookAsync(me, package, "09:00");

        var confirmation = (await QueuedEmailsAsync()).Single(e => e.To == client.Email);
        confirmation.Subject.ShouldBe("Your appointment is booked");
        confirmation.TextBody.ShouldContain("09:00–10:00");
    }

    [Fact]
    public async Task TrainerBooks_OnlyTheClientIsEmailed_AndPastBookkeepingIsSilent()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();

        await TrainerBookAsync(trainer, client, Local(_day, "09:00"));
        await TrainerBookAsync(trainer, client, Local(Today().AddDays(-1), "09:00"));

        (await QueuedEmailsAsync()).ShouldHaveSingleItem().To.ShouldBe(client.Email);
    }

    [Fact]
    public async Task ClientCancelsInTime_TellsBothThatTheCreditIsBack()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        var id = await BookAsync(me, package, "09:00");
        var before = (await QueuedEmailsAsync()).Count;

        (await me.Http.PostAsJsonAsync($"/api/me/appointments/{id}/cancel", new { reason = "Sick" }, CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var emails = (await QueuedEmailsAsync()).Skip(before).ToList();
        var notice = emails.Single(e => e.To == client.Email);
        notice.Subject.ShouldBe("Dein Termin wurde abgesagt");
        notice.TextBody.ShouldContain("wieder gutgeschrieben");
        notice.TextBody.ShouldNotContain("Sick");
        emails.Single(e => e.To == _trainerEmail).Subject.ShouldBe("Absage: Anna Muster");
    }

    [Fact]
    public async Task ClientCancelsLate_SaysTheCreditIsUsed()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var soon = Appointment.Schedule(
            client, DateTimeOffset.UtcNow.AddHours(2), 60, package, Today(), AppointmentParty.Client, null, DateTimeOffset.UtcNow.AddDays(-1)).Value;
        soon.ClearDomainEvents();
        await SaveAsync(db =>
        {
            db.ClientPackages.Update(package);
            db.Appointments.Add(soon);
        });
        var me = await SignInAsClientAsync(client.Id.Value);

        (await me.Http.PostAsJsonAsync($"/api/me/appointments/{soon.Id.Value}/cancel", new { reason = (string?)null }, CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var emails = await QueuedEmailsAsync();
        emails.Single(e => e.To == client.Email).TextBody.ShouldContain("wird die Einheit verrechnet");
        emails.Single(e => e.To == _trainerEmail).Subject.ShouldBe("Kurzfristige Absage: Anna Muster");
    }

    [Fact]
    public async Task TrainerCancels_TellsTheClientTheReasonButNotTheTrainer()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var id = await TrainerBookAsync(trainer, client, Local(_day, "09:00"));
        var version = (await trainer.Http.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/trainer/appointments/{id}", CancellationToken))
            .GetProperty("version").GetUInt32();

        (await trainer.Http.PostAsJsonAsync($"/api/trainer/appointments/{id}/cancel", new { reason = "Trainer ill", version }, CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var emails = await QueuedEmailsAsync();
        emails.ShouldAllBe(e => e.To == client.Email);
        var notice = emails.Last();
        notice.TextBody.ShouldContain("Dein Trainer hat deinen Termin");
        notice.TextBody.ShouldContain("Grund: Trainer ill");
    }

    [Fact]
    public async Task ArchivingAClient_CancelsWithoutEmails()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        await TrainerBookAsync(trainer, client, Local(_day, "09:00"));
        var before = (await QueuedEmailsAsync()).Count;

        (await trainer.Http.PostAsync($"/api/trainer/clients/{client.Id.Value}/archive", null, CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await QueuedEmailsAsync()).Count.ShouldBe(before);
    }

    private static string Weekday(DateOnly date) =>
        date.ToString("dddd", System.Globalization.CultureInfo.GetCultureInfo("de-CH"));

    private async Task<(Client Client, ClientPackage Package)> SeedClientWithPackageAsync(Language language)
    {
        var client = Client.Create("Anna", "Muster", $"anna-{Guid.NewGuid():N}@example.com", null, null, language, null, Today()).Value;
        var product = Package.Create(PackageKind.Package, $"Abo {Guid.NewGuid():N}", null, 10, 60, 1000m, "CHF", null, false, 0).Value;
        var clientPackage = ClientPackage.SellByTrainer(client, product, null, Today().AddDays(-7), DateTimeOffset.UtcNow, Today()).Value;
        await SaveAsync(db =>
        {
            db.Clients.Add(client);
            db.Packages.Add(product);
            db.ClientPackages.Add(clientPackage);
        });
        return (client, clientPackage);
    }

    private async Task<Guid> BookAsync(TestUser me, ClientPackage package, string time)
    {
        var response = await me.Http.PostAsJsonAsync(
            "/api/me/appointments", new { start = Local(_day, time), clientPackageId = package.Id.Value }, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(CancellationToken));
        return (await response.Content.ReadFromJsonAsync<CoachDili.Api.Infrastructure.IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    private static async Task<Guid> TrainerBookAsync(TestUser trainer, Client client, DateTimeOffset start)
    {
        var response = await trainer.Http.PostAsJsonAsync(
            "/api/trainer/appointments",
            new { clientId = client.Id.Value, start, durationMinutes = 60, withoutPackage = true, allowRuleOverride = true },
            CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(CancellationToken));
        return (await response.Content.ReadFromJsonAsync<CoachDili.Api.Infrastructure.IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }
}
