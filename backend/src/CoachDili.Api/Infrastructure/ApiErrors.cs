using CoachDili.Domain.Abstractions;

namespace CoachDili.Api.Infrastructure;

/// <summary>HTTP-level errors that do not originate from a handler.</summary>
public static class ApiErrors
{
    public static readonly Error AntiforgeryTokenInvalid = Error.Validation(
        "Common.AntiforgeryTokenInvalid",
        "The request is missing a valid X-XSRF-TOKEN header.");

    public static readonly Error WebhookSignatureInvalid = Error.Validation(
        "Payments.WebhookSignatureInvalid",
        "The Stripe-Signature header is missing, invalid or too old.");

    public static readonly Error WebhookPayloadInvalid =
        Error.Validation("Payments.WebhookPayloadInvalid", "The webhook payload is not a valid Stripe event.");

    public const string RateLimitedCode = "Common.RateLimited";
}
