using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Abstractions.Payments;

public static class PaymentGatewayErrors
{
    public static readonly Error ProviderUnavailable = Error.Unavailable(
        "Payments.ProviderUnavailable",
        "The payment provider is not available right now. Please try again later.");

    /// <summary>The checkout session is already completed or expired.</summary>
    public static readonly Error CheckoutSessionNotOpen =
        Error.Conflict("Payments.CheckoutSessionNotOpen", "The checkout session is no longer open.");
}
