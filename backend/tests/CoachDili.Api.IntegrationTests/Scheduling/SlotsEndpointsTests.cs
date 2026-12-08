using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Scheduling;
using CoachDili.Application.Settings.GetPracticeSettings;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Scheduling;
using CoachDili.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Scheduling;

public sealed class SlotsEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly TimeZoneInfo _zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    private readonly DateOnly _day = Today().AddDays(7);

    [Fact]
    public async Task MySlots_WithCredit_ReturnsTheFreeSlotsOfThePackageDuration()
    {
        await SetUpPracticeAsync();
        var (client, clientPackage) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var slots = await GetSlotsAsync(me, $"/api/me/slots?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}&clientPackageId={clientPackage.Id.Value}");

        LocalTimes(slots).ShouldBe(["08:00", "08:30", "09:00", "09:30", "10:00", "10:30", "11:00"]);
        slots[0].End.ShouldBe(slots[0].Start.AddMinutes(60));
    }

    [Fact]
    public async Task MySlots_AppointmentsAndTimeOff_AreNotOffered()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, clientPackage) = await SeedClientWithPackageAsync();
        await SaveAsync(db => db.Appointments.Add(
            Appointment.Schedule(client, Local(_day, "09:00"), 60, null, _day, AppointmentParty.Trainer, null, DateTimeOffset.UtcNow).Value));
        var timeOff = await trainer.Http.PostAsJsonAsync(
            "/api/trainer/time-off", new { start = Local(_day, "11:30"), end = Local(_day, "12:00") }, CancellationToken);
        timeOff.StatusCode.ShouldBe(HttpStatusCode.Created);
        var me = await SignInAsClientAsync(client.Id.Value);

        var slots = await GetSlotsAsync(me, $"/api/me/slots?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}&clientPackageId={clientPackage.Id.Value}");

        // 09:00–10:00 is taken (+10 min buffer on both sides); time off 11:30–12:00.
        LocalTimes(slots).ShouldBe(["10:30"]);
    }

    [Fact]
    public async Task MySlots_SingleSessionSoldOnline_UsesItsDuration()
    {
        await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var single = Package.Create(PackageKind.SingleSession, "Einzel 90", null, 1, 90, 120m, "CHF", 90, true, 0).Value;
        await SaveAsync(db => db.Packages.Add(single));
        var me = await SignInAsClientAsync(client.Id.Value);

        var slots = await GetSlotsAsync(me, $"/api/me/slots?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}&packageId={single.Id.Value}");

        LocalTimes(slots).ShouldBe(["08:00", "08:30", "09:00", "09:30", "10:00", "10:30"]);
    }

    [Theory]
    [InlineData(PackageKind.Package, true)]
    [InlineData(PackageKind.SingleSession, false)]
    public async Task MySlots_ProductNotBookableOnline_Returns422(PackageKind kind, bool online)
    {
        await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var product = Package.Create(kind, "Other", null, kind == PackageKind.Package ? 5 : 1, 60, 100m, "CHF", null, online, 0).Value;
        await SaveAsync(db => db.Packages.Add(product));
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.GetAsync($"/api/me/slots?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}&packageId={product.Id.Value}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(response)).ShouldBe("Orders.ProductNotAvailable");
    }

    [Fact]
    public async Task MySlots_PackageOfAnotherClient_Returns404()
    {
        await SetUpPracticeAsync();
        var (_, othersPackage) = await SeedClientWithPackageAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.GetAsync(
            $"/api/me/slots?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}&clientPackageId={othersPackage.Id.Value}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(response)).ShouldBe("ClientPackages.NotFound");
    }

    [Fact]
    public async Task MySlots_OutsideThePackageValidityOrTheHorizon_AreNotOffered()
    {
        await SetUpPracticeAsync(s => s with { MaxBookingHorizonDays = 8 });
        var (client, clientPackage) = await SeedClientWithPackageAsync(validityDays: 5);
        var me = await SignInAsClientAsync(client.Id.Value);
        var horizonDay = Today().AddDays(9);

        var invalidPackageDay = await GetSlotsAsync(me, $"/api/me/slots?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}&clientPackageId={clientPackage.Id.Value}");
        var single = Package.Create(PackageKind.SingleSession, "Einzel", null, 1, 60, 120m, "CHF", null, true, 0).Value;
        await SaveAsync(db => db.Packages.Add(single));
        var beyondHorizon = await GetSlotsAsync(me, $"/api/me/slots?from={horizonDay:yyyy-MM-dd}&to={horizonDay:yyyy-MM-dd}&packageId={single.Id.Value}");

        invalidPackageDay.ShouldBeEmpty();
        beyondHorizon.ShouldBeEmpty();
    }

    [Fact]
    public async Task MySlots_SelfBookingDisabled_Returns409()
    {
        await SetUpPracticeAsync(s => s with { ClientSelfBookingEnabled = false });
        var (client, clientPackage) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.GetAsync(
            $"/api/me/slots?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}&clientPackageId={clientPackage.Id.Value}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("Appointments.SelfBookingDisabled");
    }

    [Theory]
    [InlineData("?to=2027-01-01&packageId=00000000-0000-0000-0000-000000000001", "from", "Common.Required")]
    [InlineData("?from=2027-01-02&to=2027-01-01&packageId=00000000-0000-0000-0000-000000000001", "to", SlotErrors.DateRangeInvalid)]
    [InlineData("?from=2027-01-01&to=2027-03-04&packageId=00000000-0000-0000-0000-000000000001", "to", SlotErrors.DateRangeTooLong)]
    [InlineData("?from=2027-01-01&to=2027-01-01", "clientPackageId", SlotErrors.ProductRequired)]
    [InlineData(
        "?from=2027-01-01&to=2027-01-01&packageId=00000000-0000-0000-0000-000000000001&clientPackageId=00000000-0000-0000-0000-000000000001",
        "clientPackageId",
        SlotErrors.ProductRequired)]
    public async Task MySlots_InvalidQuery_Returns400(string queryString, string field, string code)
    {
        var (client, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.GetAsync("/api/me/slots" + queryString, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("errors");
        errors.GetProperty(field).EnumerateArray().Select(e => e.GetString()).ShouldContain(code);
    }

    [Fact]
    public async Task MySlots_RangeOf62Days_IsAllowed()
    {
        await SetUpPracticeAsync();
        var (client, clientPackage) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.GetAsync(
            $"/api/me/slots?from={_day:yyyy-MM-dd}&to={_day.AddDays(61):yyyy-MM-dd}&clientPackageId={clientPackage.Id.Value}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TrainerSlots_IgnoreTheClientLeadTime()
    {
        var trainer = await SetUpPracticeAsync(s => s with { MinBookingLeadTimeHours = 168 });
        var day = Today().AddDays(2);

        var slots = await GetSlotsAsync(trainer, $"/api/trainer/slots?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}&durationMinutes=120");

        LocalTimes(slots).ShouldBe(["08:00", "08:30", "09:00", "09:30", "10:00"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    public async Task TrainerSlots_InvalidDuration_Returns400(int durationMinutes)
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.GetAsync(
            $"/api/trainer/slots?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}&durationMinutes={durationMinutes}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("/api/me/slots", "Client")]
    [InlineData("/api/trainer/slots", "Trainer")]
    public async Task Endpoints_RequireTheirRole(string path, string role)
    {
        var anonymous = await CreateHttpsClient().GetAsync(path, CancellationToken);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var other = role == "Client" ? await SignInAsTrainerAsync() : await SignInAsClientAsync(Guid.NewGuid());
        var forbidden = await other.Http.GetAsync(path, CancellationToken);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static DateOnly Today() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _zurich).DateTime);

    private static DateTimeOffset Local(DateOnly date, string time)
    {
        var local = date.ToDateTime(TimeOnly.Parse(time, CultureInfo.InvariantCulture));
        return new DateTimeOffset(local, _zurich.GetUtcOffset(local));
    }

    private static string[] LocalTimes(IEnumerable<SlotDto> slots) =>
        [.. slots.Select(s => TimeZoneInfo.ConvertTime(s.Start, _zurich).ToString("HH:mm", CultureInfo.InvariantCulture))];

    /// <summary>
    /// Settings with lead time 6 h, horizon 60 days, buffer 10 min, 30-minute grid; availability 08:00–12:00 every day.
    /// </summary>
    private async Task<TestUser> SetUpPracticeAsync(Func<SchedulingSettingsDto, SchedulingSettingsDto>? scheduling = null)
    {
        var trainer = await SignInAsTrainerAsync();
        var settings = await trainer.Http.GetFromJsonAsync<PracticeSettingsDetailsDto>("/api/trainer/settings", CancellationToken);
        var request = new PracticeSettingsRequestBuilder().WithScheduling(scheduling ?? (s => s)).Build(settings!.Version);
        (await trainer.Http.PutAsJsonAsync("/api/trainer/settings", request, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var availability = await trainer.Http.GetFromJsonAsync<JsonElement>("/api/trainer/availability", CancellationToken);
        var rules = Enum.GetNames<DayOfWeek>().Select(day => new { dayOfWeek = day, startTime = "08:00", endTime = "12:00" });
        var saved = await trainer.Http.PutAsJsonAsync(
            "/api/trainer/availability", new { version = availability.GetProperty("version").GetUInt32(), rules }, CancellationToken);
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        return trainer;
    }

    private async Task<(Client Client, ClientPackage Package)> SeedClientWithPackageAsync(int? validityDays = null)
    {
        var now = DateTimeOffset.UtcNow;
        var client = Client.Create("Anna", "Muster", $"anna-{Guid.NewGuid():N}@example.com", null, null, Language.De, null, Today()).Value;
        var product = Package.Create(PackageKind.Package, $"Abo {Guid.NewGuid():N}", null, 10, 60, 1000m, "CHF", validityDays, false, 0).Value;
        var clientPackage = ClientPackage.SellByTrainer(client, product, null, Today(), now, Today()).Value;
        await SaveAsync(db =>
        {
            db.Clients.Add(client);
            db.Packages.Add(product);
            db.ClientPackages.Add(clientPackage);
        });
        return (client, clientPackage);
    }

    private async Task SaveAsync(Action<AppDbContext> change)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        change(db);
        await db.SaveChangesAsync(CancellationToken);
    }

    private static async Task<List<SlotDto>> GetSlotsAsync(TestUser user, string url)
    {
        var response = await user.Http.GetAsync(url, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(CancellationToken));
        return (await response.Content.ReadFromJsonAsync<List<SlotDto>>(CancellationToken)).ShouldNotBeNull();
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString();
}
