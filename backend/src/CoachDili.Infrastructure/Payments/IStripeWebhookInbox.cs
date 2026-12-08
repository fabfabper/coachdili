namespace CoachDili.Infrastructure.Payments;

public enum StripeWebhookResult
{
    Accepted,
    Duplicate,
    InvalidSignature,
    InvalidPayload,
    NotConfigured,
}

/// <summary>Verifies and stores incoming Stripe webhooks (used by the webhook endpoint).</summary>
public interface IStripeWebhookInbox
{
    /// <param name="payload">The raw request body.</param>
    /// <param name="signatureHeader">The <c>Stripe-Signature</c> header.</param>
    Task<StripeWebhookResult> ReceiveAsync(string payload, string? signatureHeader, CancellationToken cancellationToken);
}
