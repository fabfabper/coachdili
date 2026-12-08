using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Abstractions.Payments;

/// <summary>
/// Port to the online payment provider (Stripe Checkout, docs/payments.md §2). Implementations never throw for
/// provider problems: they return <see cref="PaymentGatewayErrors.ProviderUnavailable"/>.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>Creates a hosted checkout page for an order. Idempotent per order.</summary>
    Task<Result<CheckoutSession>> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken cancellationToken);

    /// <summary>Expires an open checkout session, so it can no longer be paid.</summary>
    Task<Result> ExpireCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken);
}
