using CoachDili.Domain.Clients;

namespace CoachDili.Infrastructure.Payments;

/// <summary>The Stripe Customer (<c>cus_…</c>) of a client, created lazily on the first checkout.</summary>
internal sealed class StripeCustomer
{
    public const int CustomerIdMaxLength = 255;

    private StripeCustomer()
    {
    }

    public ClientId ClientId { get; private set; }

    public string CustomerId { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }
}
