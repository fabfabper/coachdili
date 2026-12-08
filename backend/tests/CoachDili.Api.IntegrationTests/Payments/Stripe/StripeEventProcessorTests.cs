using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Api.IntegrationTests.TestUtilities.Payments;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Payments.HandlePaymentEvent;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Payments;
using CoachDili.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using Stripe;

namespace CoachDili.Api.IntegrationTests.Payments.Stripe;

public sealed class StripeEventProcessorTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private readonly RecordingPaymentEventHandler _handler = new();
    private WebApplicationFactory<Program>? _host;

    private WebApplicationFactory<Program> Host => _host ??= Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
    {
        services.RemoveAll<ICommandHandler<HandlePaymentEventCommand>>();
        services.AddSingleton<ICommandHandler<HandlePaymentEventCommand>>(_handler);
    }));

    public override async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        await base.DisposeAsync();
    }

    [Fact]
    public async Task ProcessOnce_PaidSession_IsHandledAndMarkedProcessed()
    {
        var orderId = Guid.NewGuid();
        await StoreAsync("evt_1", StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, orderId, eventId: "evt_1"));

        (await ProcessOnceAsync()).ShouldBe(1);

        _handler.Received.ShouldHaveSingleItem()
            .ShouldBe(new CheckoutSessionPaid("evt_1", "cs_test_1", orderId, "pi_test_1", Money.Create(120m, "CHF").Value));
        var stored = await LoadAsync("evt_1");
        (stored.ProcessedAt is not null, stored.FailedAt, stored.Attempts).ShouldBe((true, (DateTimeOffset?)null, 1));
        (await ProcessOnceAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task ProcessOnce_EventRequiringNoAction_IsMarkedProcessedWithoutHandling()
    {
        await StoreAsync("evt_1", StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, Guid.NewGuid(), paymentStatus: "unpaid", eventId: "evt_1"));

        await ProcessOnceAsync();

        _handler.Received.ShouldBeEmpty();
        (await LoadAsync("evt_1")).ProcessedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task ProcessOnce_HandlerRejectsTheEvent_MarksItFailedWithoutRetry()
    {
        _handler.Behavior = _ => Error.Problem("Orders.AmountMismatch", "Mismatch");
        await StoreAsync("evt_1", StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, Guid.NewGuid(), eventId: "evt_1"));

        await ProcessOnceAsync();

        var stored = await LoadAsync("evt_1");
        (stored.ProcessedAt, stored.FailedAt is not null, stored.LastError).ShouldBe(((DateTimeOffset?)null, true, "Orders.AmountMismatch"));
        (await ProcessOnceAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task ProcessOnce_HandlerThrows_SchedulesARetry()
    {
        _handler.Behavior = _ => throw new InvalidOperationException("Database down");
        await StoreAsync("evt_1", StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionExpired, Guid.NewGuid(), eventId: "evt_1"));

        await ProcessOnceAsync();

        var stored = await LoadAsync("evt_1");
        (stored.ProcessedAt, stored.FailedAt, stored.Attempts).ShouldBe(((DateTimeOffset?)null, (DateTimeOffset?)null, 1));
        stored.NextAttemptAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow);
        stored.LastError.ShouldBe("InvalidOperationException: Database down");
        (await ProcessOnceAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task ProcessOnce_UnparseablePayload_IsMarkedFailed()
    {
        await StoreAsync("evt_1", "not json");

        await ProcessOnceAsync();

        _handler.Received.ShouldBeEmpty();
        (await LoadAsync("evt_1")).FailedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task ProcessOnce_HandlesEventsInTheOrderTheyWereReceived()
    {
        await StoreAsync("evt_1", StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, Guid.NewGuid(), eventId: "evt_1"));
        await StoreAsync("evt_2", StripeTestEvents.ChargeRefunded(100, eventId: "evt_2"));

        await ProcessOnceAsync();

        _handler.Received.Select(e => e.EventId).ShouldBe(["evt_1", "evt_2"]);
    }

    private async Task StoreAsync(string eventId, string payload)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<StripeWebhookInbox>().StoreAsync(eventId, "test", payload, CancellationToken)).ShouldBeTrue();
    }

    private async Task<int> ProcessOnceAsync()
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<StripeEventProcessor>().ProcessOnceAsync(CancellationToken);
    }

    private async Task<StripeEvent> LoadAsync(string eventId)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().StripeEvents.AsNoTracking()
            .SingleAsync(e => e.EventId == eventId, CancellationToken);
    }
}
