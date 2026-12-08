using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Scheduling;

/// <summary>A period in which the trainer is unavailable; overrides the weekly availability (docs/domain.md §4.7).</summary>
public sealed class TimeOff : AggregateRoot<TimeOffId>, IAuditable
{
    public const int ReasonMaxLength = 200;

    private TimeOff(TimeOffId id)
        : base(id)
    {
    }

    private TimeOff()
    {
    }

    /// <summary>UTC.</summary>
    public DateTimeOffset Start { get; private set; }

    /// <summary>UTC, exclusive; always after <see cref="Start"/>.</summary>
    public DateTimeOffset End { get; private set; }

    /// <summary>Trainer-only note, never shown to clients.</summary>
    public string? Reason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    public static Result<TimeOff> Create(DateTimeOffset start, DateTimeOffset end, string? reason)
    {
        var timeOff = new TimeOff(TimeOffId.New());
        var applied = timeOff.Update(start, end, reason);
        return applied.IsSuccess ? timeOff : applied.Error;
    }

    public Result Update(DateTimeOffset start, DateTimeOffset end, string? reason)
    {
        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        var errors = new FieldErrors()
            .Require(end > start, "end", TimeOffErrors.EndNotAfterStart)
            .Require(trimmedReason is null || trimmedReason.Length <= ReasonMaxLength, "reason", TimeOffErrors.ReasonTooLong);
        if (errors.HasErrors)
        {
            return errors.ToError();
        }

        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
        Reason = trimmedReason;
        return Result.Success();
    }

    /// <summary>Whether the period <c>[start, end)</c> intersects this time off.</summary>
    public bool Overlaps(DateTimeOffset start, DateTimeOffset end) => Start < end && start < End;
}
