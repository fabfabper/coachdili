using System.Text.Json;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;

namespace CoachDili.Infrastructure.Payments;

internal sealed partial class StripeWebhookInbox(
    AppDbContext dbContext,
    IOptions<StripeOptions> options,
    TimeProvider clock,
    ILogger<StripeWebhookInbox> logger) : IStripeWebhookInbox
{
    public async Task<StripeWebhookResult> ReceiveAsync(string payload, string? signatureHeader, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.WebhookSecret))
        {
            LogNotConfigured(logger);
            return StripeWebhookResult.NotConfigured;
        }

        try
        {
            EventUtility.ValidateSignature(payload, signatureHeader ?? string.Empty, settings.WebhookSecret, (long)settings.WebhookTolerance.TotalSeconds);
        }
        catch (StripeException)
        {
            LogInvalidSignature(logger);
            return StripeWebhookResult.InvalidSignature;
        }

        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ParseEvent(payload, throwOnApiVersionMismatch: false);
        }
        catch (Exception exception) when (exception is JsonException or StripeException or ArgumentException)
        {
            LogInvalidPayload(logger, exception.GetType().Name);
            return StripeWebhookResult.InvalidPayload;
        }

        if (string.IsNullOrEmpty(stripeEvent.Id) || string.IsNullOrEmpty(stripeEvent.Type)
            || stripeEvent.Id.Length > StripeEvent.EventIdMaxLength || stripeEvent.Type.Length > StripeEvent.TypeMaxLength)
        {
            LogInvalidPayload(logger, "MissingIdOrType");
            return StripeWebhookResult.InvalidPayload;
        }

        var stored = await StoreAsync(stripeEvent.Id, stripeEvent.Type, payload, cancellationToken);
        LogReceived(logger, stripeEvent.Id, stripeEvent.Type, stored);
        return stored ? StripeWebhookResult.Accepted : StripeWebhookResult.Duplicate;
    }

    /// <summary>Stores an event unless its id is already known. Returns false for duplicates.</summary>
    internal async Task<bool> StoreAsync(string eventId, string type, string payload, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var written = await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO app.stripe_events (id, event_id, type, payload, received_at, attempts, next_attempt_at)
            VALUES ({Guid.CreateVersion7(now)}, {eventId}, {type}, {payload}, {now}, 0, {now})
            ON CONFLICT (event_id) DO NOTHING
            """,
            cancellationToken);
        return written == 1;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stripe webhook rejected: Stripe:WebhookSecret is not configured.")]
    private static partial void LogNotConfigured(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stripe webhook rejected: invalid signature.")]
    private static partial void LogInvalidSignature(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stripe webhook rejected: invalid payload ({Reason}).")]
    private static partial void LogInvalidPayload(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stripe webhook {EventId} ({EventType}) received; new: {Stored}.")]
    private static partial void LogReceived(ILogger logger, string eventId, string eventType, bool stored);
}
