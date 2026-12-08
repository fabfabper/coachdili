using System.Text.Json.Nodes;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Payments.HandlePaymentEvent;
using CoachDili.Domain.Abstractions;
using Stripe;

namespace CoachDili.Api.IntegrationTests.TestUtilities.Payments;

/// <summary>Stripe-shaped webhook payloads and signatures for tests.</summary>
internal static class StripeTestEvents
{
    public static string CheckoutSession(
        string type,
        Guid? orderId,
        string paymentStatus = "paid",
        long? amountTotal = 12000,
        string currency = "chf",
        string? eventId = null,
        string sessionId = "cs_test_1") =>
        Event(type, new JsonObject
        {
            ["id"] = sessionId,
            ["object"] = "checkout.session",
            ["client_reference_id"] = orderId?.ToString(),
            ["metadata"] = new JsonObject(),
            ["payment_intent"] = "pi_test_1",
            ["payment_status"] = paymentStatus,
            ["amount_total"] = amountTotal,
            ["currency"] = currency,
        }, eventId);

    public static string ChargeRefunded(long amountRefunded, string? eventId = null) =>
        Event(EventTypes.ChargeRefunded, new JsonObject
        {
            ["id"] = "ch_test_1",
            ["object"] = "charge",
            ["payment_intent"] = "pi_test_1",
            ["amount_refunded"] = amountRefunded,
            ["currency"] = "chf",
        }, eventId);

    public static string Event(string type, JsonObject dataObject, string? eventId = null) => new JsonObject
    {
        ["id"] = eventId ?? $"evt_test_{Guid.NewGuid():N}",
        ["object"] = "event",
        ["api_version"] = StripeConfiguration.ApiVersion,
        ["created"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        ["livemode"] = false,
        ["type"] = type,
        ["data"] = new JsonObject { ["object"] = dataObject },
    }.ToJsonString();

    /// <summary>A <c>Stripe-Signature</c> header (<c>t=…,v1=HMAC-SHA256(secret, "t.payload")</c>).</summary>
    public static string Sign(string payload, string secret = ApiFactory.StripeWebhookSecret, DateTimeOffset? timestamp = null) =>
        EventUtility.GenerateSignatureHeader(payload, secret, (timestamp ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds());
}

/// <summary>Replaces the payment event handler in a test host and records what it receives.</summary>
internal sealed class RecordingPaymentEventHandler : ICommandHandler<HandlePaymentEventCommand>
{
    private readonly List<PaymentEvent> _received = [];

    public Func<PaymentEvent, Result> Behavior { get; set; } = _ => Result.Success();

    public IReadOnlyList<PaymentEvent> Received
    {
        get
        {
            lock (_received)
            {
                return [.. _received];
            }
        }
    }

    public Task<Result> Handle(HandlePaymentEventCommand command, CancellationToken cancellationToken)
    {
        lock (_received)
        {
            _received.Add(command.Event);
        }

        return Task.FromResult(Behavior(command.Event));
    }
}
