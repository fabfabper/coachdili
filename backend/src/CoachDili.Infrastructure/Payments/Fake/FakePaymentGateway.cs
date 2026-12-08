using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Domain.Abstractions;
using CoachDili.Infrastructure.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Stripe;

namespace CoachDili.Infrastructure.Payments.Fake;

public enum FakeCheckoutStatus
{
    Open,
    Paid,
    Expired,
}

/// <summary>A checkout session of <see cref="FakePaymentGateway"/>.</summary>
public sealed class FakeCheckout(string sessionId, CheckoutSessionRequest request)
{
    public string SessionId { get; } = sessionId;

    public CheckoutSessionRequest Request { get; } = request;

    public FakeCheckoutStatus Status { get; internal set; } = FakeCheckoutStatus.Open;
}

/// <summary>
/// In-memory stand-in for Stripe (development, E2E and integration tests; docs/payments.md §9). Its checkout URL
/// points to the dev page <see cref="PagePath"/>, whose buttons store Stripe-shaped events in the webhook inbox, so
/// the same processing pipeline runs as with real webhooks.
/// </summary>
public sealed class FakePaymentGateway(IServiceScopeFactory scopeFactory, IOptions<AppOptions> appOptions, TimeProvider clock)
    : IPaymentGateway
{
    public const string PagePath = "/dev/fake-checkout";

    private readonly ConcurrentDictionary<string, FakeCheckout> _sessions = new(StringComparer.Ordinal);

    public Task<Result<CheckoutSession>> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken cancellationToken)
    {
        // Idempotent per order, like the Stripe idempotency key.
        var checkout = _sessions.Values.FirstOrDefault(s => s.Request.OrderId == request.OrderId)
            ?? _sessions.GetOrAdd($"cs_fake_{Guid.NewGuid():N}", id => new FakeCheckout(id, request));
        var url = appOptions.Value.BuildUrl($"{PagePath}?sessionId={checkout.SessionId}");
        return Task.FromResult<Result<CheckoutSession>>(new CheckoutSession(checkout.SessionId, url));
    }

    public async Task<Result> ExpireCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (!_sessions.TryGetValue(sessionId, out var checkout) || !TryTransition(checkout, FakeCheckoutStatus.Expired))
        {
            return PaymentGatewayErrors.CheckoutSessionNotOpen;
        }

        await StoreEventAsync(checkout, EventTypes.CheckoutSessionExpired, cancellationToken);
        return Result.Success();
    }

    public FakeCheckout? Find(string sessionId) => _sessions.GetValueOrDefault(sessionId);

    /// <summary>Simulates a successful payment. Returns the success URL, or null if the session is not open.</summary>
    public async Task<Uri?> PayAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (!_sessions.TryGetValue(sessionId, out var checkout) || !TryTransition(checkout, FakeCheckoutStatus.Paid))
        {
            return null;
        }

        await StoreEventAsync(checkout, EventTypes.CheckoutSessionCompleted, cancellationToken);
        return CheckoutUrls.Success(appOptions.Value, checkout.Request.OrderId);
    }

    /// <summary>The client leaves the checkout; like at Stripe, the session stays open until the app expires it.</summary>
    public Uri? CancelUrl(string sessionId) =>
        _sessions.TryGetValue(sessionId, out var checkout) ? CheckoutUrls.Cancelled(appOptions.Value, checkout.Request.OrderId) : null;

    private static bool TryTransition(FakeCheckout checkout, FakeCheckoutStatus status)
    {
        lock (checkout)
        {
            if (checkout.Status != FakeCheckoutStatus.Open)
            {
                return false;
            }

            checkout.Status = status;
            return true;
        }
    }

    private async Task StoreEventAsync(FakeCheckout checkout, string type, CancellationToken cancellationToken)
    {
        var eventId = $"evt_fake_{Guid.NewGuid():N}";
        var paid = type == EventTypes.CheckoutSessionCompleted;
        var session = new JsonObject
        {
            ["id"] = checkout.SessionId,
            ["object"] = "checkout.session",
            ["client_reference_id"] = checkout.Request.OrderId.ToString(),
            ["metadata"] = new JsonObject
            {
                [StripeEventMapper.OrderIdMetadataKey] = checkout.Request.OrderId.ToString(),
                [StripeEventMapper.ClientIdMetadataKey] = checkout.Request.Customer.ClientId.ToString(),
            },
            ["amount_total"] = StripeAmounts.ToMinorUnits(checkout.Request.Amount),
            ["currency"] = checkout.Request.Amount.Currency.ToLowerInvariant(),
            ["payment_intent"] = paid ? $"pi_fake_{checkout.SessionId["cs_fake_".Length..]}" : null,
            ["payment_status"] = paid ? "paid" : "unpaid",
            ["status"] = paid ? "complete" : "expired",
        };
        var stripeEvent = new JsonObject
        {
            ["id"] = eventId,
            ["object"] = "event",
            ["api_version"] = StripeConfiguration.ApiVersion,
            ["created"] = clock.GetUtcNow().ToUnixTimeSeconds(),
            ["livemode"] = false,
            ["type"] = type,
            ["data"] = new JsonObject { ["object"] = session },
        };

        await using var scope = scopeFactory.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<StripeWebhookInbox>()
            .StoreAsync(eventId, type, stripeEvent.ToJsonString(), cancellationToken);
    }
}
