using CoachDili.Domain.Common;

namespace CoachDili.Application.Abstractions.Payments;

/// <summary>
/// A verified notification from the payment provider, translated into provider-neutral terms by Infrastructure.
/// Delivered at least once: handlers must be idempotent.
/// </summary>
/// <param name="EventId">The provider's unique event id.</param>
public abstract record PaymentEvent(string EventId);

/// <summary>A checkout session was paid (immediately or after an asynchronous payment).</summary>
/// <param name="OrderId">Null if the session carries no (valid) order reference.</param>
/// <param name="AmountTotal">Null if the provider reported no amount or an unsupported currency.</param>
public sealed record CheckoutSessionPaid(
    string EventId,
    string SessionId,
    Guid? OrderId,
    string? PaymentIntentId,
    Money? AmountTotal) : PaymentEvent(EventId);

public sealed record CheckoutSessionExpired(string EventId, string SessionId, Guid? OrderId) : PaymentEvent(EventId);

/// <summary>An asynchronous payment of a checkout session failed.</summary>
public sealed record CheckoutSessionPaymentFailed(string EventId, string SessionId, Guid? OrderId) : PaymentEvent(EventId);

/// <summary>Money was refunded in the provider's dashboard. <paramref name="AmountRefunded"/> is the total so far.</summary>
public sealed record ChargeRefunded(string EventId, string PaymentIntentId, Money AmountRefunded) : PaymentEvent(EventId);
