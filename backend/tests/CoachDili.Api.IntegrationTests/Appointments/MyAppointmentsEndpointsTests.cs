using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Appointments.GetMyAppointments;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Appointments;

public sealed class MyAppointmentsEndpointsTests(ApiFactory factory) : SchedulingTestBase(factory)
{
    private const string _myAppointments = "/api/me/appointments";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly DateOnly _day = Today().AddDays(7);

    [Fact]
    public async Task Book_OfferedSlotWithAPackage_Returns201AndUsesACredit()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(
            _myAppointments, new { start = Local(_day, "09:00"), clientPackageId = package.Id.Value }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
        var booked = (await ListAsync(me, upcoming: true)).Items.ShouldHaveSingleItem();
        booked.Id.ShouldBe(id);
        (booked.Start, booked.End).ShouldBe((Local(_day, "09:00"), Local(_day, "10:00")));
        booked.Status.ShouldBe(AppointmentStatus.Scheduled);
        booked.PackageName.ShouldBe(package.Name);
        booked.FreeCancellationUntil.ShouldBe(Local(_day, "09:00").AddHours(-12));
        (await UsedCreditsAsync(package)).ShouldBe(1);
        (await ReadAsync(db => db.Appointments.SingleAsync(CancellationToken))).BookedBy.ShouldBe(AppointmentParty.Client);
    }

    [Fact]
    public async Task Book_WithoutPackageChoice_UsesTheSoonestExpiringPackage()
    {
        await SetUpPracticeAsync();
        var (client, longer) = await SeedClientWithPackageAsync(validityDays: 300);
        var product = Package.Create(PackageKind.Package, "Kurz", null, 5, 60, 500m, "CHF", 30, false, 0).Value;
        var sooner = ClientPackage.SellByTrainer(client, product, null, Today(), DateTimeOffset.UtcNow, Today()).Value;
        await SaveAsync(db =>
        {
            db.Packages.Add(product);
            db.ClientPackages.Add(sooner);
        });
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(_myAppointments, new { start = Local(_day, "09:00") }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await UsedCreditsAsync(sooner)).ShouldBe(1);
        (await UsedCreditsAsync(longer)).ShouldBe(0);
    }

    [Theory]
    [InlineData("09:10", "Appointments.NotASlot")]
    [InlineData("18:00", "Appointments.OutsideAvailability")]
    [InlineData("11:30", "Appointments.OutsideAvailability")]
    public async Task Book_StartThatIsNotAnOfferedSlot_Returns422(string time, string code)
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(
            _myAppointments, new { start = Local(_day, time), clientPackageId = package.Id.Value }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(response)).ShouldBe(code);
        (await UsedCreditsAsync(package)).ShouldBe(0);
    }

    [Fact]
    public async Task Book_WithinTheLeadTime_Returns422()
    {
        await SetUpPracticeAsync(s => s with { MinBookingLeadTimeHours = 168 });
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(
            _myAppointments, new { start = Local(Today().AddDays(3), "09:00"), clientPackageId = package.Id.Value }, CancellationToken);

        (await CodeAsync(response)).ShouldBe("Appointments.TooShortNotice");
    }

    [Fact]
    public async Task Book_BeyondTheHorizon_Returns422()
    {
        await SetUpPracticeAsync(s => s with { MaxBookingHorizonDays = 5 });
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(
            _myAppointments, new { start = Local(_day, "09:00"), clientPackageId = package.Id.Value }, CancellationToken);

        (await CodeAsync(response)).ShouldBe("Appointments.TooFarAhead");
    }

    [Fact]
    public async Task Book_PackageNotValidOnTheDay_Returns422()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync(validityDays: 3);
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(
            _myAppointments, new { start = Local(_day, "09:00"), clientPackageId = package.Id.Value }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(response)).ShouldBe("ClientPackages.NotValidOnDate");
    }

    [Theory]
    [InlineData("09:30", HttpStatusCode.Conflict, "Appointments.Overlap")]
    [InlineData("10:00", HttpStatusCode.Conflict, "Appointments.BufferConflict")]
    public async Task Book_TakenOrTooCloseSlot_Returns409(string time, HttpStatusCode status, string code)
    {
        var trainer = await SetUpPracticeAsync();
        var (other, _) = await SeedClientWithPackageAsync();
        (await trainer.Http.PostAsJsonAsync(
            "/api/trainer/appointments",
            new { clientId = other.Id.Value, start = Local(_day, "09:00"), durationMinutes = 60, withoutPackage = true, allowRuleOverride = false },
            CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(
            _myAppointments, new { start = Local(_day, time), clientPackageId = package.Id.Value }, CancellationToken);

        response.StatusCode.ShouldBe(status);
        (await CodeAsync(response)).ShouldBe(code);
    }

    [Fact]
    public async Task Book_TwoClientsForTheSameSlotAtOnce_OnlyOneGetsIt()
    {
        await SetUpPracticeAsync();
        var (anna, annasPackage) = await SeedClientWithPackageAsync();
        var (bea, beasPackage) = await SeedClientWithPackageAsync();
        var annaHttp = await SignInAsClientAsync(anna.Id.Value);
        var beaHttp = await SignInAsClientAsync(bea.Id.Value);

        var responses = await Task.WhenAll(
            annaHttp.Http.PostAsJsonAsync(_myAppointments, new { start = Local(_day, "09:00"), clientPackageId = annasPackage.Id.Value }, CancellationToken),
            beaHttp.Http.PostAsJsonAsync(_myAppointments, new { start = Local(_day, "09:00"), clientPackageId = beasPackage.Id.Value }, CancellationToken));

        responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        (await CodeAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict))).ShouldBe("Appointments.Overlap");
        ((await UsedCreditsAsync(annasPackage)) + (await UsedCreditsAsync(beasPackage))).ShouldBe(1);
    }

    [Fact]
    public async Task Book_MoreThanTheMaximumOpenBookings_Returns422()
    {
        await SetUpPracticeAsync(s => s with { MaxOpenBookingsPerClient = 2 });
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        foreach (var day in new[] { _day, _day.AddDays(1) })
        {
            (await me.Http.PostAsJsonAsync(_myAppointments, new { start = Local(day, "09:00"), clientPackageId = package.Id.Value }, CancellationToken))
                .StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var response = await me.Http.PostAsJsonAsync(
            _myAppointments, new { start = Local(_day.AddDays(2), "09:00"), clientPackageId = package.Id.Value }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(response)).ShouldBe("Appointments.TooManyOpenBookings");
    }

    [Fact]
    public async Task Book_PackageOfAnotherClient_Returns404()
    {
        await SetUpPracticeAsync();
        var (_, othersPackage) = await SeedClientWithPackageAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(
            _myAppointments, new { start = Local(_day, "09:00"), clientPackageId = othersPackage.Id.Value }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UsedCreditsAsync(othersPackage)).ShouldBe(0);
    }

    [Fact]
    public async Task Book_SelfBookingDisabled_Returns409()
    {
        await SetUpPracticeAsync(s => s with { ClientSelfBookingEnabled = false });
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(
            _myAppointments, new { start = Local(_day, "09:00"), clientPackageId = package.Id.Value }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("Appointments.SelfBookingDisabled");
    }

    [Fact]
    public async Task Cancel_BeforeTheDeadline_ReleasesTheCredit()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        var id = await BookAsync(me, Local(_day, "09:00"), package);

        var response = await me.Http.PostAsJsonAsync($"{_myAppointments}/{id}/cancel", new { reason = "Sick" }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cancelled = (await ListAsync(me, upcoming: false)).Items.ShouldHaveSingleItem();
        (cancelled.Status, cancelled.CancelledBy, cancelled.CancellationReason).ShouldBe((AppointmentStatus.Cancelled, AppointmentParty.Client, "Sick"));
        (await ListAsync(me, upcoming: true)).Items.ShouldBeEmpty();
        (await UsedCreditsAsync(package)).ShouldBe(0);
    }

    [Fact]
    public async Task Cancel_AfterTheDeadline_IsALateCancellationThatUsesTheCredit()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var soon = await SeedAppointmentAsync(client, package, DateTimeOffset.UtcNow.AddHours(2));
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync($"{_myAppointments}/{soon.Id.Value}/cancel", new { reason = (string?)null }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync(db => db.Appointments.SingleAsync(CancellationToken))).Status.ShouldBe(AppointmentStatus.LateCancelled);
        (await UsedCreditsAsync(package)).ShouldBe(1);
    }

    [Fact]
    public async Task Cancel_AfterTheStart_Returns422()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var started = await SeedAppointmentAsync(client, package, DateTimeOffset.UtcNow.AddMinutes(-10));
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync($"{_myAppointments}/{started.Id.Value}/cancel", new { reason = (string?)null }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(response)).ShouldBe("Appointments.AlreadyStarted");
    }

    [Fact]
    public async Task CancelAndList_OtherClientsAppointments_AreNotVisible()
    {
        await SetUpPracticeAsync();
        var (other, othersPackage) = await SeedClientWithPackageAsync();
        var othersAppointment = await SeedAppointmentAsync(other, othersPackage, Local(_day, "09:00"));
        var (client, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var cancel = await me.Http.PostAsJsonAsync($"{_myAppointments}/{othersAppointment.Id.Value}/cancel", new { reason = (string?)null }, CancellationToken);

        cancel.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ListAsync(me, upcoming: true)).Items.ShouldBeEmpty();
        (await ListAsync(me, upcoming: false)).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task List_PastAppointments_AreNewestFirst()
    {
        await SetUpPracticeAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var older = await SeedAppointmentAsync(client, null, Local(Today().AddDays(-3), "09:00"));
        var newer = await SeedAppointmentAsync(client, null, Local(Today().AddDays(-1), "09:00"));
        var upcoming = await SeedAppointmentAsync(client, package, Local(_day, "09:00"));
        var me = await SignInAsClientAsync(client.Id.Value);

        var past = await ListAsync(me, upcoming: false);
        var next = await ListAsync(me, upcoming: true);

        past.Items.Select(a => a.Id).ShouldBe([newer.Id.Value, older.Id.Value]);
        next.Items.Select(a => a.Id).ShouldBe([upcoming.Id.Value]);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/cancel")]
    public async Task Endpoints_RequireTheClientRole(string method, string suffix)
    {
        var anonymous = await SendAsync(CreateHttpsClient(), method, suffix);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var trainer = await SignInAsTrainerAsync();
        var forbidden = await SendAsync(trainer.Http, method, suffix);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<Guid> BookAsync(TestUser me, DateTimeOffset start, ClientPackage package)
    {
        var response = await me.Http.PostAsJsonAsync(_myAppointments, new { start, clientPackageId = package.Id.Value }, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(CancellationToken));
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    /// <summary>Stored directly (as if booked earlier), bypassing the booking rules.</summary>
    private async Task<Appointment> SeedAppointmentAsync(Client client, ClientPackage? package, DateTimeOffset start)
    {
        var now = DateTimeOffset.UtcNow;
        var appointment = Appointment.Schedule(
            client, start, 60, package, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, Zurich).DateTime), AppointmentParty.Trainer, null, now.AddDays(-30)).Value;
        await SaveAsync(db =>
        {
            if (package is not null)
            {
                db.ClientPackages.Update(package);
            }

            db.Appointments.Add(appointment);
        });
        return appointment;
    }

    private static async Task<PagedList<MyAppointmentDto>> ListAsync(TestUser me, bool upcoming) =>
        (await me.Http.GetFromJsonAsync<PagedList<MyAppointmentDto>>($"{_myAppointments}?upcoming={upcoming}", _json, CancellationToken)).ShouldNotBeNull();

    private Task<int> UsedCreditsAsync(ClientPackage package) =>
        ReadAsync(db => db.ClientPackages.Where(p => p.Id == package.Id).Select(p => p.UsedCredits).SingleAsync(CancellationToken));

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, string method, string suffix)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), _myAppointments + suffix)
        {
            Content = method == "POST" ? JsonContent.Create(new { start = DateTimeOffset.UtcNow.AddDays(7) }) : null,
        };
        return await http.SendAsync(request, CancellationToken);
    }
}
