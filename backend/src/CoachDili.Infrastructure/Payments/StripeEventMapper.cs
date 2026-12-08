using CoachDili.Application.Abstractions.Payments;
using Stripe;
using Stripe.Checkout;

namespace CoachDili.Infrastructure.Payments;

/// <summary>Translates the Stripe events we handle (docs/payments.md §4) into provider-neutral payment events.</summary>
internal static class StripeEventMapper
{
    public const string OrderIdMetadataKey = "orderId";
    public const string ClientIdMetadataKey = "clientId";

    /// <summary>Null for events that require no action (other types, or a completed session that is not paid yet).</summary>
    public static PaymentEvent? Map(Event stripeEvent) => (stripeEvent.Type, stripeEvent.Data?.Object) switch
    {
        (EventTypes.CheckoutSessionCompleted, Session { PaymentStatus: "paid" } session) => Paid(stripeEvent, session),
        (EventTypes.CheckoutSessionAsyncPaymentSucceeded, Session session) => Paid(stripeEvent, session),
        (EventTypes.CheckoutSessionAsyncPaymentFailed, Session session) =>
            new CheckoutSessionPaymentFailed(stripeEvent.Id, session.Id, OrderId(session)),
        (EventTypes.CheckoutSessionExpired, Session session) => new CheckoutSessionExpired(stripeEvent.Id, session.Id, OrderId(session)),
        (EventTypes.ChargeRefunded, Charge { PaymentIntentId: { } paymentIntentId } charge)
            when StripeAmounts.FromMinorUnits(charge.AmountRefunded, charge.Currency) is { } refunded =>
            new ChargeRefunded(stripeEvent.Id, paymentIntentId, refunded),
        _ => null,
    };

    private static CheckoutSessionPaid Paid(Event stripeEvent, Session session) => new(
        stripeEvent.Id,
        session.Id,
        OrderId(session),
        session.PaymentIntentId,
        StripeAmounts.FromMinorUnits(session.AmountTotal, session.Currency));

    private static Guid? OrderId(Session session)
    {
        if (Guid.TryParse(session.ClientReferenceId, out var fromReference))
        {
            return fromReference;
        }

        return session.Metadata is { } metadata
            && metadata.TryGetValue(OrderIdMetadataKey, out var value)
            && Guid.TryParse(value, out var fromMetadata)
                ? fromMetadata
                : null;
    }
}
