namespace CoachDili.Infrastructure.Outbox;

internal static class OutboxMessageTypes
{
    public const string Email = "Email";
}

/// <summary>
/// A side effect towards an external system, stored in the same transaction as the change that caused it and
/// executed afterwards by <see cref="OutboxProcessor"/> (at least once).
/// </summary>
internal sealed class OutboxMessage
{
    public const int TypeMaxLength = 100;
    public const int LastErrorMaxLength = 2000;

    private OutboxMessage()
    {
    }

    public Guid Id { get; private set; }

    public string Type { get; private set; } = string.Empty;

    /// <summary>JSON; its shape depends on <see cref="Type"/>.</summary>
    public string Payload { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Number of times the message was claimed for processing.</summary>
    public int Attempts { get; private set; }

    /// <summary>Due time; while a processor works on the message, the end of its lease.</summary>
    public DateTimeOffset NextAttemptAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public string? LastError { get; private set; }

    public static OutboxMessage Create(string type, string payload, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        Type = type,
        Payload = payload,
        CreatedAt = now,
        NextAttemptAt = now,
    };
}
