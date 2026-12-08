namespace CoachDili.Infrastructure.Payments;

/// <summary>
/// Stripe configuration (docs/payments.md §7). Keys are secrets: user-secrets locally, Key Vault / env vars in
/// production. Never stored in the database or sent to the frontend.
/// </summary>
public sealed class StripeOptions
{
    public const string SectionName = "Stripe";

    /// <summary><c>sk_test_…</c> / <c>sk_live_…</c>. Without it, checkouts fail with <c>Payments.ProviderUnavailable</c>.</summary>
    public string? SecretKey { get; set; }

    /// <summary><c>whsec_…</c> of the webhook endpoint. Without it, webhooks are rejected with 503.</summary>
    public string? WebhookSecret { get; set; }

    /// <summary>Accepted age of a webhook signature (replay protection).</summary>
    public TimeSpan WebhookTolerance { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Development/E2E without a Stripe account: <see cref="Fake.FakePaymentGateway"/> and the dev-only
    /// <c>/dev/fake-checkout</c> page. Not allowed in Production (the app fails to start).
    /// </summary>
    public bool UseFakeGateway { get; set; }
}
