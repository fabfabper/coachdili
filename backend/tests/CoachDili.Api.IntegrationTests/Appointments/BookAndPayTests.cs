using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Appointments.ExpireHolds;
using CoachDili.Application.Appointments.StartBookAndPay;
using CoachDili.Application.Orders.GetMyOrder;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using CoachDili.Infrastructure.Payments;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Appointments;

public sealed class BookAndPayTests(ApiFactory factory) : SchedulingTestBase(factory)
{
    private const string _checkout = "/api/me/appointments/checkout";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly DateOnly _day = Today().AddDays(7);

    [Fact]
    public async Task Start_HoldsTheSlotAndReturnsTheCheckout()
    {
        await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var (other, othersPackage) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);

        var response = await me.Http.PostAsJsonAsync(_checkout, new { packageId = single.Id.Value, start = Local(_day, "09:00") }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var checkout = (await response.Content.ReadFromJsonAsync<BookAndPayResponse>(CancellationToken)).ShouldNotBeNull();
        response.Headers.Location.ShouldBe(new Uri($"/api/me/orders/{checkout.OrderId}", UriKind.Relative));
        checkout.CheckoutUrl.AbsolutePath.ShouldBe("/dev/fake-checkout");
        var order = await GetOrderAsync(me, checkout.OrderId);
        (order.Purpose, order.Status, order.AppointmentId, order.AppointmentStatus)
            .ShouldBe((OrderPurpose.BookAndPay, OrderStatus.Pending, (Guid?)checkout.AppointmentId, (AppointmentStatus?)AppointmentStatus.PendingPayment));
        // PostgreSQL stores microseconds; the response carries the in-memory value (100 ns ticks on Linux).
        checkout.HoldExpiresAt.ShouldBe(order.ExpiresAt, TimeSpan.FromMilliseconds(1));
        (await OfferedStartsAsync(other, othersPackage)).ShouldNotContain(Local(_day, "09:00"));
    }

    [Fact]
    public async Task Pay_ConfirmsTheAppointmentWithTheNewCredit()
    {
        await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        var checkout = await StartAsync(me, single, "09:00");

        await PayAsync(checkout);
        await ProcessInboxAsync();

        var order = await GetOrderAsync(me, checkout.OrderId);
        (order.Status, order.AppointmentStatus).ShouldBe((OrderStatus.Paid, (AppointmentStatus?)AppointmentStatus.Scheduled));
        var appointment = await LoadAppointmentAsync(checkout.AppointmentId);
        appointment.ClientPackageId.ShouldBe(ClientPackageId.From(order.ClientPackageId!.Value));
        appointment.HoldExpiresAt.ShouldBeNull();
        var package = await ReadAsync(db => db.ClientPackages.SingleAsync(p => p.Id == appointment.ClientPackageId, CancellationToken));
        (package.SessionCount, package.UsedCredits).ShouldBe((1, 1));
        var emails = await QueuedEmailsAsync();
        emails.Single(e => e.To == client.Email).Subject.ShouldBe("Dein Termin ist gebucht");
        emails.Single(e => e.To == "info@dili.test").Subject.ShouldBe("Neue Buchung: Anna Muster");
        emails.Count.ShouldBe(2);
    }

    [Fact]
    public async Task CancelOrder_ReleasesTheHold()
    {
        var trainer = await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        var checkout = await StartAsync(me, single, "09:00");

        var response = await me.Http.PostAsync($"/api/me/orders/{checkout.OrderId}/cancel", null, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await LoadAppointmentAsync(checkout.AppointmentId)).Status.ShouldBe(AppointmentStatus.HoldExpired);
        var trainerBooking = await trainer.Http.PostAsJsonAsync(
            "/api/trainer/appointments",
            new { clientId = client.Id.Value, start = Local(_day, "09:00"), durationMinutes = 60, withoutPackage = true, allowRuleOverride = false },
            CancellationToken);
        trainerBooking.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ExpiredSession_ReleasesTheHold()
    {
        await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        var checkout = await StartAsync(me, single, "09:00");
        var sessionId = (await LoadOrderAsync(checkout.OrderId)).StripeCheckoutSessionId!;

        await ExpireSessionAtProviderAsync(sessionId);
        await ProcessInboxAsync();

        (await GetOrderAsync(me, checkout.OrderId)).Status.ShouldBe(OrderStatus.Expired);
        (await LoadAppointmentAsync(checkout.AppointmentId)).Status.ShouldBe(AppointmentStatus.HoldExpired);
    }

    [Fact]
    public async Task HoldExpiryJob_ExpiresOverdueOrdersAndHolds()
    {
        await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var past = DateTimeOffset.UtcNow.AddHours(-2);
        var timeout = TimeSpan.FromMinutes(30);
        var hold = Appointment.HoldForPayment(client, Local(_day, "09:00"), 60, past, timeout).Value;
        var bookAndPay = Order.BookAndPay(client, single, hold, past, timeout).Value;
        var buy = Order.BuyProduct(client, single, past, timeout).Value;
        var current = Appointment.HoldForPayment(client, Local(_day, "11:00"), 60, DateTimeOffset.UtcNow, timeout).Value;
        var currentOrder = Order.BookAndPay(client, single, current, DateTimeOffset.UtcNow, timeout).Value;
        await SaveAsync(db =>
        {
            db.Appointments.AddRange(hold, current);
            db.Orders.AddRange(bookAndPay, buy, currentOrder);
        });

        var expired = await RunHoldExpiryAsync();

        expired.ShouldBe(2);
        (await LoadOrderAsync(bookAndPay.Id.Value)).Status.ShouldBe(OrderStatus.Expired);
        (await LoadOrderAsync(buy.Id.Value)).Status.ShouldBe(OrderStatus.Expired);
        (await LoadAppointmentAsync(hold.Id.Value)).Status.ShouldBe(AppointmentStatus.HoldExpired);
        (await LoadOrderAsync(currentOrder.Id.Value)).Status.ShouldBe(OrderStatus.Pending);
        (await LoadAppointmentAsync(current.Id.Value)).Status.ShouldBe(AppointmentStatus.PendingPayment);
        (await RunHoldExpiryAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task LatePayment_SlotStillFree_ConfirmsTheAppointment()
    {
        await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        var checkout = await StartAsync(me, single, "09:00");
        await ExpireInOurSystemAsync(checkout);

        await PayAsync(checkout);
        await ProcessInboxAsync();

        var order = await GetOrderAsync(me, checkout.OrderId);
        (order.Status, order.AppointmentStatus).ShouldBe((OrderStatus.Paid, (AppointmentStatus?)AppointmentStatus.Scheduled));
    }

    [Fact]
    public async Task LatePayment_SlotTaken_KeepsTheCreditForRebooking()
    {
        var trainer = await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var (other, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        var checkout = await StartAsync(me, single, "09:00");
        await ExpireInOurSystemAsync(checkout);
        (await trainer.Http.PostAsJsonAsync(
            "/api/trainer/appointments",
            new { clientId = other.Id.Value, start = Local(_day, "09:00"), durationMinutes = 60, withoutPackage = true, allowRuleOverride = false },
            CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Created);

        await PayAsync(checkout);
        await ProcessInboxAsync();

        var order = await GetOrderAsync(me, checkout.OrderId);
        (order.Status, order.AppointmentStatus).ShouldBe((OrderStatus.Paid, (AppointmentStatus?)AppointmentStatus.HoldExpired));
        var package = await ReadAsync(db => db.ClientPackages.SingleAsync(p => p.Id == ClientPackageId.From(order.ClientPackageId!.Value), CancellationToken));
        package.RemainingCredits.ShouldBe(1);
        var emails = await QueuedEmailsAsync();
        emails.Single(e => e.To == client.Email).Subject.ShouldBe("Deine Zahlung ist eingegangen – bitte wähle einen neuen Termin");
        emails.Single(e => e.To == "info@dili.test" && e.Subject.StartsWith("Verspätete", StringComparison.Ordinal)).TextBody.ShouldContain("Anna Muster");
        emails.ShouldNotContain(e => e.Subject == "Danke für deinen Kauf");
    }

    [Fact]
    public async Task Start_AgainWhilePending_CancelsThePreviousCheckout()
    {
        await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (client, _) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        var first = await StartAsync(me, single, "09:00");

        var second = await StartAsync(me, single, "09:00");

        (await GetOrderAsync(me, first.OrderId)).Status.ShouldBe(OrderStatus.Cancelled);
        (await LoadAppointmentAsync(first.AppointmentId)).Status.ShouldBe(AppointmentStatus.HoldExpired);
        (await GetOrderAsync(me, second.OrderId)).Status.ShouldBe(OrderStatus.Pending);
        (await LoadAppointmentAsync(second.AppointmentId)).Status.ShouldBe(AppointmentStatus.PendingPayment);
    }

    [Fact]
    public async Task Start_TwoClientsForTheSameSlotAtOnce_OnlyOneHoldsIt()
    {
        await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (anna, _) = await SeedClientWithPackageAsync();
        var (bea, _) = await SeedClientWithPackageAsync();
        var annaHttp = await SignInAsClientAsync(anna.Id.Value);
        var beaHttp = await SignInAsClientAsync(bea.Id.Value);
        var body = new { packageId = single.Id.Value, start = Local(_day, "09:00") };

        var responses = await Task.WhenAll(
            annaHttp.Http.PostAsJsonAsync(_checkout, body, CancellationToken),
            beaHttp.Http.PostAsJsonAsync(_checkout, body, CancellationToken));

        responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        (await CodeAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict))).ShouldBe("Appointments.Overlap");
        (await ReadAsync(db => db.Appointments.CountAsync(a => a.Status == AppointmentStatus.PendingPayment, CancellationToken))).ShouldBe(1);
    }

    [Fact]
    public async Task Start_SlotHeldByAnotherClient_Returns409()
    {
        await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (anna, _) = await SeedClientWithPackageAsync();
        var (bea, _) = await SeedClientWithPackageAsync();
        await StartAsync(await SignInAsClientAsync(anna.Id.Value), single, "09:00");
        var beaHttp = await SignInAsClientAsync(bea.Id.Value);

        var response = await beaHttp.Http.PostAsJsonAsync(_checkout, new { packageId = single.Id.Value, start = Local(_day, "09:30") }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("Appointments.Overlap");
    }

    [Fact]
    public async Task Start_ProductOrSlotNotBookable_IsRejectedWithoutAHold()
    {
        var trainer = await SetUpPracticeAsync();
        var single = await SeedSingleSessionAsync();
        var (client, package) = await SeedClientWithPackageAsync();
        var me = await SignInAsClientAsync(client.Id.Value);
        var packageProductId = await ReadAsync(db => db.ClientPackages.Where(p => p.Id == package.Id).Select(p => p.PackageId.Value).SingleAsync(CancellationToken));

        var multiSession = await me.Http.PostAsJsonAsync(_checkout, new { packageId = packageProductId, start = Local(_day, "09:00") }, CancellationToken);
        var notASlot = await me.Http.PostAsJsonAsync(_checkout, new { packageId = single.Id.Value, start = Local(_day, "09:10") }, CancellationToken);
        await UpdateSchedulingAsync(trainer, onlinePayments: false);
        var paymentsOff = await me.Http.PostAsJsonAsync(_checkout, new { packageId = single.Id.Value, start = Local(_day, "09:00") }, CancellationToken);

        multiSession.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(multiSession)).ShouldBe("Orders.ProductNotAvailable");
        notASlot.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CodeAsync(notASlot)).ShouldBe("Appointments.NotASlot");
        paymentsOff.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(paymentsOff)).ShouldBe("Orders.OnlinePaymentsDisabled");
        (await ReadAsync(db => db.Appointments.CountAsync(CancellationToken))).ShouldBe(0);
        (await ReadAsync(db => db.Orders.CountAsync(CancellationToken))).ShouldBe(0);
    }

    [Fact]
    public async Task Start_RequiresTheClientRole()
    {
        var anonymous = await CreateHttpsClient().PostAsJsonAsync(_checkout, new { packageId = Guid.NewGuid(), start = DateTimeOffset.UtcNow }, CancellationToken);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var trainer = await SignInAsTrainerAsync();
        var forbidden = await trainer.Http.PostAsJsonAsync(_checkout, new { packageId = Guid.NewGuid(), start = DateTimeOffset.UtcNow }, CancellationToken);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<Package> SeedSingleSessionAsync()
    {
        var single = Package.Create(PackageKind.SingleSession, $"Einzel {Guid.NewGuid():N}", null, 1, 60, 120m, "CHF", 90, true, 0).Value;
        await SaveAsync(db => db.Packages.Add(single));
        return single;
    }

    private async Task<BookAndPayResponse> StartAsync(TestUser me, Package single, string localTime)
    {
        var response = await me.Http.PostAsJsonAsync(_checkout, new { packageId = single.Id.Value, start = Local(_day, localTime) }, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(CancellationToken));
        return (await response.Content.ReadFromJsonAsync<BookAndPayResponse>(CancellationToken)).ShouldNotBeNull();
    }

    /// <summary>Pays through the fake checkout page, like a client would.</summary>
    private async Task PayAsync(BookAndPayResponse checkout)
    {
        var http = Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        var response = await http.PostAsync(checkout.CheckoutUrl.PathAndQuery.Replace("?", "/pay?", StringComparison.Ordinal), content: null, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    private async Task ExpireSessionAtProviderAsync(string sessionId)
    {
        var gateway = Factory.Services.GetRequiredService<CoachDili.Infrastructure.Payments.Fake.FakePaymentGateway>();
        (await gateway.ExpireCheckoutSessionAsync(sessionId, CancellationToken)).IsSuccess.ShouldBeTrue();
    }

    /// <summary>The hold and order expired on our side (as by the job) while the checkout page stays payable.</summary>
    private Task ExpireInOurSystemAsync(BookAndPayResponse checkout) => SaveAsync(async db =>
    {
        var order = await db.Orders.SingleAsync(o => o.Id == OrderId.From(checkout.OrderId), CancellationToken);
        var hold = await db.Appointments.SingleAsync(a => a.Id == AppointmentId.From(checkout.AppointmentId), CancellationToken);
        order.Expire().IsSuccess.ShouldBeTrue();
        hold.ExpireHold().IsSuccess.ShouldBeTrue();
    });

    private async Task<int> ProcessInboxAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<StripeEventProcessor>().ProcessOnceAsync(CancellationToken);
    }

    private async Task<int> RunHoldExpiryAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ICommandHandler<ExpireHoldsCommand, int>>()
            .Handle(new ExpireHoldsCommand(100), CancellationToken);
        return result.Value;
    }

    private async Task<List<DateTimeOffset>> OfferedStartsAsync(Client client, ClientPackage package)
    {
        var http = await SignInAsClientAsync(client.Id.Value);
        var slots = await http.Http.GetFromJsonAsync<List<JsonElement>>(
            $"/api/me/slots?from={_day:yyyy-MM-dd}&to={_day:yyyy-MM-dd}&clientPackageId={package.Id.Value}", CancellationToken);
        return [.. slots!.Select(s => s.GetProperty("start").GetDateTimeOffset())];
    }

    private static async Task UpdateSchedulingAsync(TestUser trainer, bool onlinePayments)
    {
        var current = await trainer.Http.GetFromJsonAsync<JsonElement>("/api/trainer/settings", CancellationToken);
        var request = new PracticeSettingsRequestBuilder()
            .WithPayments(p => p with { OnlinePaymentsEnabled = onlinePayments })
            .Build(current.GetProperty("version").GetUInt32());
        (await trainer.Http.PutAsJsonAsync("/api/trainer/settings", request, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<MyOrderDto> GetOrderAsync(TestUser me, Guid orderId) =>
        (await me.Http.GetFromJsonAsync<MyOrderDto>($"/api/me/orders/{orderId}", _json, CancellationToken)).ShouldNotBeNull();

    private Task<Order> LoadOrderAsync(Guid orderId) =>
        ReadAsync(db => db.Orders.AsNoTracking().SingleAsync(o => o.Id == OrderId.From(orderId), CancellationToken));

    private Task<Appointment> LoadAppointmentAsync(Guid appointmentId) =>
        ReadAsync(db => db.Appointments.AsNoTracking().SingleAsync(a => a.Id == AppointmentId.From(appointmentId), CancellationToken));
}
