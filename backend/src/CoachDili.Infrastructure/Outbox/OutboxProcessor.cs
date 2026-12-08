using System.Text.Json;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Jobs;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Outbox;

/// <summary>
/// Executes due outbox messages. Messages are claimed with a lease in a short statement (<c>FOR UPDATE SKIP LOCKED</c>),
/// so several processors can run at once and no row lock is held while talking to the SMTP server.
/// </summary>
internal sealed partial class OutboxProcessor(
    AppDbContext dbContext,
    IEmailTransport emailTransport,
    TimeProvider clock,
    IOptions<OutboxOptions> options,
    ILogger<OutboxProcessor> logger) : IBatchProcessor
{
    public int BatchSize => options.Value.BatchSize;

    /// <summary>Processes one batch of due messages and returns how many were claimed.</summary>
    public async Task<int> ProcessOnceAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow();
        var leaseUntil = now + settings.Lease;

        var messages = await dbContext.OutboxMessages
            .FromSql($"""
                UPDATE app.outbox_messages
                SET attempts = attempts + 1, next_attempt_at = {leaseUntil}
                WHERE id IN (
                    SELECT id FROM app.outbox_messages
                    WHERE processed_at IS NULL AND attempts < {settings.MaxAttempts} AND next_attempt_at <= {now}
                    ORDER BY next_attempt_at
                    LIMIT {settings.BatchSize}
                    FOR UPDATE SKIP LOCKED)
                RETURNING *
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // RETURNING does not keep the subquery's order.
        foreach (var message in messages.OrderBy(m => m.CreatedAt))
        {
            await ProcessAsync(message, settings, cancellationToken);
        }

        return messages.Count;
    }

    private async Task ProcessAsync(OutboxMessage message, OutboxOptions settings, CancellationToken cancellationToken)
    {
        try
        {
            await ExecuteAsync(message, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            await MarkFailedAsync(message, exception, settings, cancellationToken);
            return;
        }

        await dbContext.OutboxMessages
            .Where(m => m.Id == message.Id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(m => m.ProcessedAt, clock.GetUtcNow()).SetProperty(m => m.LastError, (string?)null),
                cancellationToken);
    }

    private Task ExecuteAsync(OutboxMessage message, CancellationToken cancellationToken) => message.Type switch
    {
        OutboxMessageTypes.Email => emailTransport.SendAsync(
            JsonSerializer.Deserialize<EmailPayload>(message.Payload)
                ?? throw new InvalidOperationException("The email payload is empty."),
            cancellationToken),
        _ => throw new InvalidOperationException($"Unknown outbox message type '{message.Type}'."),
    };

    private async Task MarkFailedAsync(OutboxMessage message, Exception exception, OutboxOptions settings, CancellationToken cancellationToken)
    {
        // Exception messages (e.g. SMTP mailbox errors) can contain addresses: they go to the table, not to the log.
        var error = $"{exception.GetType().Name}: {exception.Message}";
        if (error.Length > OutboxMessage.LastErrorMaxLength)
        {
            error = error[..OutboxMessage.LastErrorMaxLength];
        }

        var retryDelay = RetryDelay(message.Attempts, settings);
        await dbContext.OutboxMessages
            .Where(m => m.Id == message.Id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(m => m.NextAttemptAt, clock.GetUtcNow() + retryDelay).SetProperty(m => m.LastError, error),
                cancellationToken);

        if (message.Attempts >= settings.MaxAttempts)
        {
            LogGivenUp(logger, message.Id, message.Type, message.Attempts, exception.GetType().Name);
        }
        else
        {
            LogRetryScheduled(logger, message.Id, message.Type, message.Attempts, exception.GetType().Name, retryDelay);
        }
    }

    /// <param name="attempts">Attempts so far, including the failed one (≥ 1).</param>
    internal static TimeSpan RetryDelay(int attempts, OutboxOptions settings)
    {
        var factor = Math.Pow(2, Math.Min(attempts - 1, 30));
        var delay = settings.RetryBaseDelay * factor;
        return delay < settings.MaxRetryDelay ? delay : settings.MaxRetryDelay;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox message {MessageId} ({Type}) failed on attempt {Attempt} with {ExceptionType}; retrying in {RetryDelay}.")]
    private static partial void LogRetryScheduled(ILogger logger, Guid messageId, string type, int attempt, string exceptionType, TimeSpan retryDelay);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox message {MessageId} ({Type}) failed on attempt {Attempt} with {ExceptionType}; giving up.")]
    private static partial void LogGivenUp(ILogger logger, Guid messageId, string type, int attempt, string exceptionType);
}
