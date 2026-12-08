using System.Text.Json;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Payments.HandlePaymentEvent;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Infrastructure.Jobs;
using CoachDili.Infrastructure.Outbox;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;

namespace CoachDili.Infrastructure.Payments;

/// <summary>
/// Handles stored Stripe events through <see cref="HandlePaymentEventCommand"/>. Claiming works like the outbox
/// (lease + <c>FOR UPDATE SKIP LOCKED</c>) and uses the same tuning (<see cref="OutboxOptions"/>). Exceptions are
/// retried with backoff; events that can never succeed are marked failed and kept for inspection.
/// </summary>
internal sealed partial class StripeEventProcessor(
    AppDbContext dbContext,
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    IOptions<OutboxOptions> options,
    ILogger<StripeEventProcessor> logger) : IBatchProcessor
{
    public int BatchSize => options.Value.BatchSize;

    public async Task<int> ProcessOnceAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow();
        var leaseUntil = now + settings.Lease;

        var events = await dbContext.StripeEvents
            .FromSql($"""
                UPDATE app.stripe_events
                SET attempts = attempts + 1, next_attempt_at = {leaseUntil}
                WHERE id IN (
                    SELECT id FROM app.stripe_events
                    WHERE processed_at IS NULL AND failed_at IS NULL AND attempts < {settings.MaxAttempts} AND next_attempt_at <= {now}
                    ORDER BY received_at
                    LIMIT {settings.BatchSize}
                    FOR UPDATE SKIP LOCKED)
                RETURNING *
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // RETURNING does not keep the subquery's order.
        foreach (var stripeEvent in events.OrderBy(e => e.ReceivedAt))
        {
            await ProcessAsync(stripeEvent, settings, cancellationToken);
        }

        return events.Count;
    }

    private async Task ProcessAsync(StripeEvent stripeEvent, OutboxOptions settings, CancellationToken cancellationToken)
    {
        PaymentEvent? paymentEvent;
        try
        {
            paymentEvent = StripeEventMapper.Map(EventUtility.ParseEvent(stripeEvent.Payload, throwOnApiVersionMismatch: false));
        }
        catch (Exception exception) when (exception is JsonException or StripeException or ArgumentException)
        {
            await MarkFailedAsync(stripeEvent, $"Unparseable: {exception.GetType().Name}", cancellationToken);
            return;
        }

        if (paymentEvent is null)
        {
            LogIgnored(logger, stripeEvent.EventId, stripeEvent.Type);
            await MarkProcessedAsync(stripeEvent, cancellationToken);
            return;
        }

        try
        {
            // A fresh scope per event: the handler's unit of work must not see another event's changes.
            await using var scope = scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<HandlePaymentEventCommand>>();
            var result = await handler.Handle(new HandlePaymentEventCommand(paymentEvent), cancellationToken);
            if (result.IsFailure && (result.Error == CommonErrors.ConcurrencyConflict || result.Error == AppointmentErrors.Overlap))
            {
                // Another event or booking changed the same data at the same time: retrying will see the new state.
                await ScheduleRetryAsync(stripeEvent, result.Error.Code, settings, cancellationToken);
                return;
            }

            if (result.IsFailure)
            {
                await MarkFailedAsync(stripeEvent, result.Error.Code, cancellationToken);
                return;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            await ScheduleRetryAsync(stripeEvent, $"{exception.GetType().Name}: {exception.Message}", settings, cancellationToken, exception.GetType().Name);
            return;
        }

        await MarkProcessedAsync(stripeEvent, cancellationToken);
    }

    private async Task MarkProcessedAsync(StripeEvent stripeEvent, CancellationToken cancellationToken) =>
        await dbContext.StripeEvents
            .Where(e => e.Id == stripeEvent.Id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.ProcessedAt, clock.GetUtcNow()).SetProperty(e => e.LastError, (string?)null),
                cancellationToken);

    private async Task MarkFailedAsync(StripeEvent stripeEvent, string error, CancellationToken cancellationToken)
    {
        LogFailed(logger, stripeEvent.EventId, stripeEvent.Type, error);
        await dbContext.StripeEvents
            .Where(e => e.Id == stripeEvent.Id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.FailedAt, clock.GetUtcNow()).SetProperty(e => e.LastError, Truncate(error)),
                cancellationToken);
        await AlertTrainerAsync(stripeEvent, error, cancellationToken);
    }

    // docs/payments.md §4: the trainer is alerted (at the practice contact email) when an event cannot be processed.
    private async Task AlertTrainerAsync(StripeEvent stripeEvent, string error, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var settings = await scope.ServiceProvider.GetRequiredService<ISettingsProvider>().GetAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(settings.Practice.ContactEmail))
        {
            return;
        }

        scope.ServiceProvider.GetRequiredService<IEmailSender>().Enqueue(
            settings.Practice.ContactEmail,
            settings.DefaultLanguage,
            new PaymentEventFailedEmail(stripeEvent.EventId, stripeEvent.Type, error));
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync(cancellationToken);
    }

    private async Task ScheduleRetryAsync(
        StripeEvent stripeEvent,
        string error,
        OutboxOptions settings,
        CancellationToken cancellationToken,
        string? exceptionType = null)
    {
        var retryDelay = OutboxProcessor.RetryDelay(stripeEvent.Attempts, settings);
        await dbContext.StripeEvents
            .Where(e => e.Id == stripeEvent.Id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(e => e.NextAttemptAt, clock.GetUtcNow() + retryDelay)
                    .SetProperty(e => e.LastError, Truncate(error)),
                cancellationToken);

        if (stripeEvent.Attempts >= settings.MaxAttempts)
        {
            LogGivenUp(logger, stripeEvent.EventId, stripeEvent.Type, stripeEvent.Attempts, exceptionType ?? error);
        }
        else
        {
            LogRetryScheduled(logger, stripeEvent.EventId, stripeEvent.Type, stripeEvent.Attempts, exceptionType ?? error, retryDelay);
        }
    }

    private static string Truncate(string error) =>
        error.Length > StripeEvent.LastErrorMaxLength ? error[..StripeEvent.LastErrorMaxLength] : error;

    [LoggerMessage(Level = LogLevel.Debug, Message = "Stripe event {EventId} ({EventType}) requires no action.")]
    private static partial void LogIgnored(ILogger logger, string eventId, string eventType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Stripe event {EventId} ({EventType}) failed permanently: {Error}.")]
    private static partial void LogFailed(ILogger logger, string eventId, string eventType, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stripe event {EventId} ({EventType}) failed on attempt {Attempt} with {ExceptionType}; retrying in {RetryDelay}.")]
    private static partial void LogRetryScheduled(ILogger logger, string eventId, string eventType, int attempt, string exceptionType, TimeSpan retryDelay);

    // Exception messages may contain personal data: they go to the table, not to the log.
    [LoggerMessage(Level = LogLevel.Error, Message = "Stripe event {EventId} ({EventType}) failed on attempt {Attempt} with {ExceptionType}; giving up.")]
    private static partial void LogGivenUp(ILogger logger, string eventId, string eventType, int attempt, string exceptionType);
}
