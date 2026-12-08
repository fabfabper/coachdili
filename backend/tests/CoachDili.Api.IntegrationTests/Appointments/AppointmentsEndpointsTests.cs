using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Api.Endpoints;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Appointments;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Appointments;

public sealed class AppointmentsEndpointsTests(ApiFactory factory) : SchedulingTestBase(factory)
{
    private const string _appointments = "/api/trainer/appointments";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private readonly DateOnly _day = Today().AddDays(7);

    [Fact]
    public async Task Create_WithoutPackageChoice_UsesTheDefaultPackageAndReturns201()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();

        var response = await trainer.Http.PostAsJsonAsync(_appointments, NewAppointment(client, "09:00") with { Location = " Studio " }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
        response.Headers.Location.ShouldBe(new Uri($"{_appointments}/{id}", UriKind.Relative));
        var appointment = await GetAsync(trainer, id);
        appointment.ClientId.ShouldBe(client.Id.Value);
        appointment.ClientName.ShouldBe("Anna Muster");
        appointment.ClientPackageId.ShouldBe(package.Id.Value);
        appointment.PackageName.ShouldBe(package.Name);
        (appointment.Start, appointment.End).ShouldBe((Local(_day, "09:00"), Local(_day, "10:00")));
        appointment.Status.ShouldBe(AppointmentStatus.Scheduled);
        appointment.BookedBy.ShouldBe(AppointmentParty.Trainer);
        appointment.Location.ShouldBe("Studio");
        (await UsedCreditsAsync(package)).ShouldBe(1);
    }

    [Fact]
    public async Task Create_WithoutPackage_UsesNoCredit()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();

        var id = await CreateAsync(trainer, NewAppointment(client, "09:00") with { WithoutPackage = true });

        (await GetAsync(trainer, id)).ClientPackageId.ShouldBeNull();
        (await UsedCreditsAsync(package)).ShouldBe(0);
    }

    [Fact]
    public async Task Create_NoPackageWithTheDuration_Returns422()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();

        var response = await trainer.Http.PostAsJsonAsync(_appointments, NewAppointment(client, "09:00") with { DurationMinutes = 90 }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(response)).ShouldBe("Appointments.NoUsablePackage");
    }

    [Fact]
    public async Task Create_PackageOfAnotherClient_Returns404()
    {
        var trainer = await SetUpPracticeAsync();
        var (_, othersPackage) = await SeedClientWithPackageAsync();
        var (client, _) = await SeedClientWithPackageAsync();

        var response = await trainer.Http.PostAsJsonAsync(
            _appointments, NewAppointment(client, "09:00") with { ClientPackageId = othersPackage.Id.Value }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(response)).ShouldBe("ClientPackages.NotFound");
    }

    [Fact]
    public async Task Create_UnknownClient_Returns404()
    {
        var trainer = await SetUpPracticeAsync();

        var response = await trainer.Http.PostAsJsonAsync(
            _appointments, new CreateAppointmentRequest(Guid.NewGuid(), Local(_day, "09:00"), 60, null, true, null, false), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("07:30", "Appointments.OutsideAvailability")]
    [InlineData("11:30", "Appointments.OutsideAvailability")]
    public async Task Create_OutsideAvailability_Returns422UnlessOverridden(string time, string code)
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();

        var refused = await trainer.Http.PostAsJsonAsync(_appointments, NewAppointment(client, time), CancellationToken);
        var overridden = await trainer.Http.PostAsJsonAsync(_appointments, NewAppointment(client, time) with { AllowRuleOverride = true }, CancellationToken);

        refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(refused)).ShouldBe(code);
        overridden.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Create_DuringTimeOff_Returns422()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        (await trainer.Http.PostAsJsonAsync("/api/trainer/time-off", new { start = Local(_day, "09:30"), end = Local(_day, "09:45") }, CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var response = await trainer.Http.PostAsJsonAsync(_appointments, NewAppointment(client, "09:00"), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(response)).ShouldBe("Appointments.DuringTimeOff");
    }

    [Fact]
    public async Task Create_WithinTheBuffer_Returns409UnlessOverridden()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        await CreateAsync(trainer, NewAppointment(client, "09:00"));

        var refused = await trainer.Http.PostAsJsonAsync(_appointments, NewAppointment(client, "10:00"), CancellationToken);
        var overridden = await trainer.Http.PostAsJsonAsync(_appointments, NewAppointment(client, "10:00") with { AllowRuleOverride = true }, CancellationToken);

        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(refused)).ShouldBe("Appointments.BufferConflict");
        overridden.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Create_Overlap_Returns409EvenWithOverride()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        await CreateAsync(trainer, NewAppointment(client, "09:00"));

        var response = await trainer.Http.PostAsJsonAsync(_appointments, NewAppointment(client, "09:30") with { AllowRuleOverride = true }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("Appointments.Overlap");
        (await UsedCreditsAsync(package)).ShouldBe(1);
    }

    [Fact]
    public async Task Create_InvalidFields_Returns400()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();

        var choice = await trainer.Http.PostAsJsonAsync(
            _appointments, NewAppointment(client, "09:00") with { WithoutPackage = true, ClientPackageId = package.Id.Value }, CancellationToken);
        var duration = await trainer.Http.PostAsJsonAsync(
            _appointments, NewAppointment(client, "09:00") with { WithoutPackage = true, DurationMinutes = 50 }, CancellationToken);

        choice.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes(await ReadJsonAsync(choice), "clientPackageId").ShouldBe(["Appointments.PackageChoiceInvalid"]);
        duration.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes(await ReadJsonAsync(duration), "durationMinutes").ShouldBe([AppointmentErrors.DurationInvalid]);
    }

    [Fact]
    public async Task Calendar_ReturnsAppointmentsOfTheDaysSortedAndWithoutExpiredHolds()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var (other, _) = await SeedClientWithPackageAsync();
        var late = await CreateAsync(trainer, NewAppointment(client, "11:00"));
        var early = await CreateAsync(trainer, NewAppointment(other, "08:00"));
        var nextDay = await CreateAsync(trainer, NewAppointment(client, "08:00") with { Start = Local(_day.AddDays(1), "08:00") });
        var expiredHold = Appointment.HoldForPayment(client, Local(_day, "09:30"), 60, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(30)).Value;
        expiredHold.ExpireHold();
        await SaveAsync(db => db.Appointments.Add(expiredHold));

        var day = await ListAsync(trainer, $"?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}");
        var clientsDays = await ListAsync(trainer, $"?from={_day:yyyy-MM-dd}&to={_day.AddDays(1):yyyy-MM-dd}&clientId={client.Id.Value}");

        day.Select(a => a.Id).ShouldBe([early, late]);
        clientsDays.Select(a => a.Id).ShouldBe([late, nextDay]);
    }

    [Fact]
    public async Task Calendar_InvalidRange_Returns400()
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.GetAsync($"{_appointments}?from=2027-01-01&to=2027-03-05", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes(await ReadJsonAsync(response), "to").ShouldBe(["Slots.DateRangeTooLong"]);
    }

    [Fact]
    public async Task Reschedule_FreeSlot_MovesTheAppointment()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var id = await CreateAsync(trainer, NewAppointment(client, "08:00"));
        var version = (await GetAsync(trainer, id)).Version;

        // Overlaps its own old time, which must not count as a conflict.
        var response = await trainer.Http.PostAsJsonAsync(
            $"{_appointments}/{id}/reschedule", new { start = Local(_day, "08:30"), version, allowRuleOverride = false }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var moved = await GetAsync(trainer, id);
        (moved.Start, moved.End).ShouldBe((Local(_day, "08:30"), Local(_day, "09:30")));
        moved.Version.ShouldNotBe(version);
    }

    [Fact]
    public async Task Reschedule_OutsideAvailabilityOrStaleVersion_IsRejected()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var id = await CreateAsync(trainer, NewAppointment(client, "08:00"));
        var version = (await GetAsync(trainer, id)).Version;

        var outside = await trainer.Http.PostAsJsonAsync(
            $"{_appointments}/{id}/reschedule", new { start = Local(_day, "18:00"), version, allowRuleOverride = false }, CancellationToken);
        var stale = await trainer.Http.PostAsJsonAsync(
            $"{_appointments}/{id}/reschedule", new { start = Local(_day, "09:00"), version = version + 1, allowRuleOverride = false }, CancellationToken);

        outside.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(outside)).ShouldBe("Appointments.OutsideAvailability");
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(stale)).ShouldBe("Common.ConcurrencyConflict");
        (await GetAsync(trainer, id)).Start.ShouldBe(Local(_day, "08:00"));
    }

    [Fact]
    public async Task Cancel_ReleasesTheCreditAndCannotBeRepeated()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var id = await CreateAsync(trainer, NewAppointment(client, "09:00"));
        var version = (await GetAsync(trainer, id)).Version;

        var response = await trainer.Http.PostAsJsonAsync($"{_appointments}/{id}/cancel", new { reason = "Ill", version }, CancellationToken);
        var again = await trainer.Http.PostAsJsonAsync(
            $"{_appointments}/{id}/cancel", new { reason = (string?)null, version = (await GetAsync(trainer, id)).Version }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cancelled = await GetAsync(trainer, id);
        (cancelled.Status, cancelled.CancelledBy, cancelled.CancellationReason).ShouldBe((AppointmentStatus.Cancelled, AppointmentParty.Trainer, "Ill"));
        (await UsedCreditsAsync(package)).ShouldBe(0);
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(again)).ShouldBe("Appointments.InvalidStatusTransition");
    }

    [Fact]
    public async Task LateCancel_KeepsTheCreditUsed()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var id = await CreateAsync(trainer, NewAppointment(client, "09:00"));

        var response = await trainer.Http.PostAsJsonAsync(
            $"{_appointments}/{id}/late-cancel", new { reason = (string?)null, version = (await GetAsync(trainer, id)).Version }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(trainer, id)).Status.ShouldBe(AppointmentStatus.LateCancelled);
        (await UsedCreditsAsync(package)).ShouldBe(1);
    }

    [Fact]
    public async Task CompleteAndNoShow_OnlyAfterTheStart_AndThePastAppearsInTheReviewList()
    {
        var trainer = await SetUpPracticeAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var future = await CreateAsync(trainer, NewAppointment(client, "09:00"));
        var past = await CreateAsync(trainer, NewAppointment(client, "09:00") with
        {
            Start = Local(Today().AddDays(-1), "09:00"),
            WithoutPackage = true,
            AllowRuleOverride = true,
        });

        var toReview = await trainer.Http.GetFromJsonAsync<PagedList<AppointmentDto>>($"{_appointments}/to-review", _json, CancellationToken);
        var tooEarly = await trainer.Http.PostAsJsonAsync(
            $"{_appointments}/{future}/complete", new { version = (await GetAsync(trainer, future)).Version }, CancellationToken);
        var noShow = await trainer.Http.PostAsJsonAsync(
            $"{_appointments}/{past}/no-show", new { version = (await GetAsync(trainer, past)).Version }, CancellationToken);
        var corrected = await trainer.Http.PostAsJsonAsync(
            $"{_appointments}/{past}/complete", new { version = (await GetAsync(trainer, past)).Version }, CancellationToken);

        toReview.ShouldNotBeNull().Items.Select(a => a.Id).ShouldBe([past]);
        tooEarly.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(tooEarly)).ShouldBe("Appointments.NotStartedYet");
        noShow.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        corrected.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(trainer, past)).Status.ShouldBe(AppointmentStatus.Completed);
        (await trainer.Http.GetFromJsonAsync<PagedList<AppointmentDto>>($"{_appointments}/to-review", _json, CancellationToken))
            .ShouldNotBeNull().Items.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("GET", "/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/cancel")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/complete")]
    public async Task UnknownAppointment_Returns404(string method, string suffix)
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await SendAsync(trainer.Http, method, suffix);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(response)).ShouldBe("Appointments.NotFound");
    }

    [Theory]
    [InlineData("GET", "?from=2027-01-01&to=2027-01-02")]
    [InlineData("GET", "/to-review")]
    [InlineData("GET", "/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/reschedule")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/cancel")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/late-cancel")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/complete")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/no-show")]
    public async Task Endpoints_RequireTheTrainerRole(string method, string suffix)
    {
        var anonymous = await SendAsync(CreateHttpsClient(), method, suffix);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var client = await SignInAsClientAsync(Guid.NewGuid());
        var forbidden = await SendAsync(client.Http, method, suffix);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private CreateAppointmentRequest NewAppointment(Client client, string localTime) =>
        new(client.Id.Value, Local(_day, localTime), 60, null, false, null, false);

    private static async Task<Guid> CreateAsync(TestUser trainer, CreateAppointmentRequest request)
    {
        var response = await trainer.Http.PostAsJsonAsync(_appointments, request, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(CancellationToken));
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    private static async Task<AppointmentDto> GetAsync(TestUser trainer, Guid id) =>
        (await trainer.Http.GetFromJsonAsync<AppointmentDto>($"{_appointments}/{id}", _json, CancellationToken)).ShouldNotBeNull();

    private static async Task<List<AppointmentDto>> ListAsync(TestUser trainer, string queryString) =>
        (await trainer.Http.GetFromJsonAsync<List<AppointmentDto>>(_appointments + queryString, _json, CancellationToken)).ShouldNotBeNull();

    private Task<int> UsedCreditsAsync(ClientPackage package) =>
        ReadAsync(db => db.ClientPackages.Where(p => p.Id == package.Id).Select(p => p.UsedCredits).SingleAsync(CancellationToken));

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, string method, string suffix)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), _appointments + suffix)
        {
            Content = method == "POST" ? JsonContent.Create(new { version = 1 }) : null,
        };
        return await http.SendAsync(request, CancellationToken);
    }

    private static string?[] Codes(JsonElement problem, string field) =>
        [.. problem.GetProperty("errors").GetProperty(field).EnumerateArray().Select(e => e.GetString())];

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
