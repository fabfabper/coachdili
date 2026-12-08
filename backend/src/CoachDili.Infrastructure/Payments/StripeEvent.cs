namespace CoachDili.Infrastructure.Payments;

/// <summary>
/// Inbox entry for a verified Stripe webhook event (docs/payments.md §4). The unique <see cref="EventId"/> makes
/// receiving idempotent; <see cref="StripeEventProcessor"/> handles stored events at least once.
/// </summary>
internal sealed class StripeEvent
{
    public const int EventIdMaxLength = 255;
    public const int TypeMaxLength = 100;
    public const int LastErrorMaxLength = 2000;

    private StripeEvent()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Stripe's event id (<c>evt_…</c>).</summary>
    public string EventId { get; private set; } = string.Empty;

    public string Type { get; private set; } = string.Empty;

    /// <summary>The raw JSON exactly as received (it was signed in this form).</summary>
    public string Payload { get; private set; } = string.Empty;

    public DateTimeOffset ReceivedAt { get; private set; }

    public int Attempts { get; private set; }

    /// <summary>Due time; while a processor works on the event, the end of its lease.</summary>
    public DateTimeOffset NextAttemptAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    /// <summary>Set when the event can never succeed (unparseable or rejected by the handler); it is not retried.</summary>
    public DateTimeOffset? FailedAt { get; private set; }

    public string? LastError { get; private set; }
}
