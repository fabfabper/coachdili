using CoachDili.Domain.Common;

namespace CoachDili.Application.Abstractions.Payments;

/// <summary>
/// Everything the provider needs for one checkout. Only email, full name and the client id are sent about the client
/// (never trainer notes or other personal data).
/// </summary>
/// <param name="Amount">From the order snapshot, never from user input.</param>
/// <param name="ExpiresAt">Provider limits apply (Stripe: 30 minutes to 24 hours from now).</param>
public sealed record CheckoutSessionRequest(
    Guid OrderId,
    CheckoutCustomer Customer,
    string ProductName,
    Money Amount,
    Language Language,
    DateTimeOffset ExpiresAt);

public sealed record CheckoutCustomer(Guid ClientId, string Email, string FullName);

/// <param name="SessionId">Opaque provider reference (Stripe: <c>cs_…</c>).</param>
/// <param name="Url">Where the client is redirected to pay.</param>
public sealed record CheckoutSession(string SessionId, Uri Url);
