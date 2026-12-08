using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Payments;

public static class PaymentErrors
{
    public const string AmountInvalid = "Payments.AmountInvalid";
    public const string MethodInvalid = "Payments.MethodInvalid";
    public const string PaidAtInvalid = "Payments.PaidAtInvalid";
    public const string NoteTooLong = "Payments.NoteTooLong";
    public const string VoidReasonRequired = "Payments.VoidReasonRequired";
    public const string VoidReasonTooLong = "Payments.VoidReasonTooLong";

    public static readonly Error AlreadyVoided = Error.Conflict("Payments.AlreadyVoided", "The payment is already voided.");

    public static readonly Error StripePaymentNotVoidable = Error.Problem(
        "Payments.StripePaymentNotVoidable",
        "Stripe payments cannot be voided in the app. Refund them in the Stripe Dashboard.");

    public static readonly Error NotAStripePayment =
        Error.Problem("Payments.NotAStripePayment", "Refunds can only be applied to Stripe payments.");

    public static readonly Error RefundInvalid =
        Error.Problem("Payments.RefundInvalid", "The refunded amount does not fit the payment (currency or amount).");

    public static Error NotFoundForPaymentIntent(string paymentIntentId) =>
        Error.NotFound("Payments.NotFound", $"No payment for payment intent '{paymentIntentId}' was found.");

    public static Error NotFound(Guid id) => Error.NotFound("Payments.NotFound", $"Payment '{id}' was not found.");
}
