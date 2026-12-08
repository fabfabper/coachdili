using System.Net.Http.Json;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Api.IntegrationTests.TestUtilities.Payments;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Common;
using CoachDili.Application.Me.GetMyPackages;
using CoachDili.Application.Me.GetMyPayments;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using EventTypes = Stripe.EventTypes;

namespace CoachDili.Api.IntegrationTests.Orders;

public sealed class OrderFulfilmentTests(ApiFactory factory) : OrderTestBase(factory)
{
    [Fact]
    public async Task Pay_CreatesAFullyPaidClientPackageAStripePaymentAndAConfirmationEmail()
    {
        var (client, order) = await PendingOrderAsync();

        await PayAsync(order);
        (await ProcessInboxAsync()).ShouldBe(1);

        var paid = await GetOrderAsync(client, order.OrderId);
        paid.Status.ShouldBe(OrderStatus.Paid);
        paid.PaidAt.ShouldNotBeNull();

        var package = (await client.Http.GetFromJsonAsync<List<MyPackageDto>>("/api/me/packages", Json, CancellationToken)).ShouldNotBeNull().ShouldHaveSingleItem();
        package.Id.ShouldBe(paid.ClientPackageId!.Value);
        (package.Name, package.RemainingCredits, package.Status, package.OutstandingAmount)
            .ShouldBe(("10er-Abo", 10, ClientPackageStatus.Active, new MoneyDto(0m, "CHF")));
        package.ValidUntil.ShouldBe(package.ValidFrom.AddDays(180));

        var payment = (await client.Http.GetFromJsonAsync<PagedList<MyPaymentDto>>("/api/me/payments", Json, CancellationToken)).ShouldNotBeNull().Items.ShouldHaveSingleItem();
        (payment.Method, payment.Amount, payment.ClientPackageId).ShouldBe((PaymentMethod.Stripe, new MoneyDto(1000m, "CHF"), (Guid?)package.Id));
        (await LoadOrderAsync(order.OrderId)).StripePaymentIntentId.ShouldStartWith("pi_fake_");

        var email = (await QueuedEmailsAsync()).ShouldHaveSingleItem();
        email.To.ShouldBe("anna@example.com");
        email.Subject.ShouldBe("Thank you for your purchase");
        email.TextBody.ShouldContain("\"10er-Abo\"");
        email.TextBody.ShouldContain("CHF 1,000.00");
        email.TextBody.ShouldContain("https://coachdili.test/client/packages");
        email.TextBody.ShouldNotContain("Knee");
    }

    [Fact]
    public async Task Fulfilment_SameOrderConfirmedByDifferentEvents_CreatesOnePackageAndPayment()
    {
        var (_, order) = await PendingOrderAsync();

        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, order.OrderId, amountTotal: 100000, eventId: "evt_1"));
        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionAsyncPaymentSucceeded, order.OrderId, amountTotal: 100000, eventId: "evt_2"));
        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, order.OrderId, amountTotal: 100000, eventId: "evt_1"));
        (await ProcessInboxAsync()).ShouldBe(2);

        (await QueryAsync(db => db.ClientPackages.CountAsync(CancellationToken))).ShouldBe(1);
        (await QueryAsync(db => db.Payments.CountAsync(CancellationToken))).ShouldBe(1);
        (await QueuedEmailsAsync()).Count.ShouldBe(1);
        (await QueryAsync(db => db.StripeEvents.CountAsync(e => e.ProcessedAt != null, CancellationToken))).ShouldBe(2);
    }

    [Fact]
    public async Task Fulfilment_ConcurrentEventsForTheSameOrder_CreateOnePackage()
    {
        var (_, order) = await PendingOrderAsync();
        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, order.OrderId, amountTotal: 100000, eventId: "evt_1"));
        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionAsyncPaymentSucceeded, order.OrderId, amountTotal: 100000, eventId: "evt_2"));

        // Two processors claim one event each (SKIP LOCKED) and fulfil the same order at the same time.
        var claimed = await Task.WhenAll(ProcessOneEventAsync(), ProcessOneEventAsync());

        claimed.Sum().ShouldBe(2);
        (await QueryAsync(db => db.ClientPackages.CountAsync(CancellationToken))).ShouldBe(1);
        (await QueryAsync(db => db.Payments.CountAsync(CancellationToken))).ShouldBe(1);
        (await LoadOrderAsync(order.OrderId)).Status.ShouldBe(OrderStatus.Paid);
        // The loser either saw the paid order or lost the race and is retried later — never marked failed.
        (await QueryAsync(db => db.StripeEvents.CountAsync(e => e.FailedAt != null, CancellationToken))).ShouldBe(0);
    }

    [Theory]
    [InlineData(99999L, "chf")]
    [InlineData(100000L, "eur")]
    public async Task Fulfilment_AmountMismatch_LeavesTheOrderPendingMarksTheEventFailedAndAlertsTheTrainer(long amount, string currency)
    {
        var trainer = await SignInAsTrainerAsync();
        await UpdateSettingsAsync(trainer, s => s.WithPractice(p => p with { ContactEmail = "trainer@dili.test" }));
        var (client, order) = await PendingOrderAsync(trainer);

        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, order.OrderId, amountTotal: amount, currency: currency, eventId: "evt_1"));
        await ProcessInboxAsync();

        (await GetOrderAsync(client, order.OrderId)).Status.ShouldBe(OrderStatus.Pending);
        (await QueryAsync(db => db.ClientPackages.CountAsync(CancellationToken))).ShouldBe(0);
        var stored = await QueryAsync(db => db.StripeEvents.SingleAsync(CancellationToken));
        (stored.FailedAt is not null, stored.LastError).ShouldBe((true, "Orders.AmountMismatch"));

        var alert = (await QueuedEmailsAsync()).ShouldHaveSingleItem();
        alert.To.ShouldBe("trainer@dili.test");
        alert.TextBody.ShouldContain("evt_1");
        alert.TextBody.ShouldContain("Orders.AmountMismatch");
    }

    [Fact]
    public async Task Fulfilment_UnknownOrder_MarksTheEventFailed()
    {
        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, Guid.NewGuid(), amountTotal: 100000, eventId: "evt_1"));

        await ProcessInboxAsync();

        (await QueryAsync(db => db.StripeEvents.SingleAsync(CancellationToken))).LastError.ShouldBe("Orders.NotFound");
    }

    [Theory]
    [InlineData(EventTypes.CheckoutSessionExpired, OrderStatus.Expired)]
    [InlineData(EventTypes.CheckoutSessionAsyncPaymentFailed, OrderStatus.Failed)]
    public async Task Close_PendingOrder_SetsTheStatus(string eventType, OrderStatus expected)
    {
        var (client, order) = await PendingOrderAsync();

        await PostWebhookAsync(StripeTestEvents.CheckoutSession(eventType, order.OrderId, paymentStatus: "unpaid"));
        await ProcessInboxAsync();

        (await GetOrderAsync(client, order.OrderId)).Status.ShouldBe(expected);
    }

    [Fact]
    public async Task Fulfilment_PaymentAfterExpiry_IsStillFulfilled()
    {
        var (client, order) = await PendingOrderAsync();
        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionExpired, order.OrderId, paymentStatus: "unpaid", eventId: "evt_1"));
        await ProcessInboxAsync();

        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, order.OrderId, amountTotal: 100000, eventId: "evt_2"));
        await ProcessInboxAsync();

        (await GetOrderAsync(client, order.OrderId)).Status.ShouldBe(OrderStatus.Paid);
        (await QueryAsync(db => db.ClientPackages.CountAsync(CancellationToken))).ShouldBe(1);
    }

    [Fact]
    public async Task Close_AfterPayment_LeavesTheOrderPaid()
    {
        var (client, order) = await PendingOrderAsync();
        await PayAsync(order);
        await ProcessInboxAsync();

        await PostWebhookAsync(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionExpired, order.OrderId, paymentStatus: "unpaid"));
        await ProcessInboxAsync();

        (await GetOrderAsync(client, order.OrderId)).Status.ShouldBe(OrderStatus.Paid);
        (await QueryAsync(db => db.StripeEvents.CountAsync(e => e.FailedAt != null, CancellationToken))).ShouldBe(0);
    }

    [Fact]
    public async Task Refund_UpdatesTheRefundedAmountAndTheOutstandingAmount()
    {
        var (client, order) = await PendingOrderAsync();
        await PayAsync(order);
        await ProcessInboxAsync();
        var paymentIntentId = (await LoadOrderAsync(order.OrderId)).StripePaymentIntentId!;

        await PostWebhookAsync(StripeTestEvents.Event(EventTypes.ChargeRefunded, new System.Text.Json.Nodes.JsonObject
        {
            ["id"] = "ch_1",
            ["object"] = "charge",
            ["payment_intent"] = paymentIntentId,
            ["amount_refunded"] = 25000,
            ["currency"] = "chf",
        }));
        await ProcessInboxAsync();

        var payment = (await client.Http.GetFromJsonAsync<PagedList<MyPaymentDto>>("/api/me/payments", Json, CancellationToken))!.Items.Single();
        payment.RefundedAmount.ShouldBe(new MoneyDto(250m, "CHF"));
        var package = (await client.Http.GetFromJsonAsync<List<MyPackageDto>>("/api/me/packages", Json, CancellationToken))!.Single();
        package.OutstandingAmount.ShouldBe(new MoneyDto(250m, "CHF"));
    }

    [Fact]
    public async Task Refund_UnknownPaymentIntent_MarksTheEventFailed()
    {
        await PostWebhookAsync(StripeTestEvents.ChargeRefunded(100, eventId: "evt_1"));

        await ProcessInboxAsync();

        (await QueryAsync(db => db.StripeEvents.SingleAsync(CancellationToken))).LastError.ShouldBe("Payments.NotFound");
    }

    [Fact]
    public async Task Order_LocksThePracticeCurrency()
    {
        var (_, order) = await PendingOrderAsync();
        await using var scope = Factory.Services.CreateAsyncScope();

        (await scope.ServiceProvider.GetRequiredService<Application.Abstractions.Settings.ICurrencyUsage>().IsInUseAsync(CancellationToken)).ShouldBeTrue();
        order.OrderId.ShouldNotBe(Guid.Empty);
    }

    private async Task<(TestUser Client, Application.Orders.CreateOrder.CreateOrderResponse Order)> PendingOrderAsync(TestUser? trainer = null)
    {
        trainer ??= await SignInAsTrainerAsync();
        var product = await CreateProductAsync(trainer);
        var client = await SignInAsClientAsync(await CreateClientAsync(trainer));
        return (client, await CreateOrderAsync(client, product));
    }

    private async Task<int> ProcessOneEventAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var processor = new CoachDili.Infrastructure.Payments.StripeEventProcessor(
            services.GetRequiredService<CoachDili.Infrastructure.Persistence.AppDbContext>(),
            services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System,
            Microsoft.Extensions.Options.Options.Create(new CoachDili.Infrastructure.Outbox.OutboxOptions { BatchSize = 1 }),
            NullLogger<CoachDili.Infrastructure.Payments.StripeEventProcessor>.Instance);
        return await processor.ProcessOnceAsync(CancellationToken);
    }
}
