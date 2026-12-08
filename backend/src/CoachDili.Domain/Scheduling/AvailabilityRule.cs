using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Scheduling;

/// <summary>A weekly time window in which clients may book, as wall-clock times in the practice time zone.</summary>
public sealed record AvailabilityRule
{
    private AvailabilityRule(DayOfWeek dayOfWeek, TimeOnly startTime, TimeOnly endTime)
    {
        DayOfWeek = dayOfWeek;
        StartTime = startTime;
        EndTime = endTime;
    }

    public DayOfWeek DayOfWeek { get; }

    public TimeOnly StartTime { get; }

    /// <summary>Exclusive; always after <see cref="StartTime"/> on the same day.</summary>
    public TimeOnly EndTime { get; }

    /// <summary>Times must be whole minutes; errors are keyed <c>dayOfWeek</c>, <c>startTime</c>, <c>endTime</c>.</summary>
    public static Result<AvailabilityRule> Create(DayOfWeek dayOfWeek, TimeOnly startTime, TimeOnly endTime)
    {
        var errors = new FieldErrors()
            .Require(Enum.IsDefined(dayOfWeek), "dayOfWeek", AvailabilityErrors.DayOfWeekInvalid)
            .Require(IsWholeMinute(startTime), "startTime", AvailabilityErrors.TimeInvalid)
            .Require(IsWholeMinute(endTime), "endTime", AvailabilityErrors.TimeInvalid);
        if (!errors.HasErrors)
        {
            errors.Require(endTime > startTime, "endTime", AvailabilityErrors.EndNotAfterStart);
        }

        return errors.HasErrors ? errors.ToError() : new AvailabilityRule(dayOfWeek, startTime, endTime);
    }

    /// <summary>Monday first (ISO week), for sorting and display.</summary>
    public static int WeekOrder(DayOfWeek dayOfWeek) => ((int)dayOfWeek + 6) % 7;

    /// <summary>Windows that only touch (one ends when the other starts) do not overlap.</summary>
    public bool Overlaps(AvailabilityRule other) =>
        DayOfWeek == other.DayOfWeek && StartTime < other.EndTime && other.StartTime < EndTime;

    private static bool IsWholeMinute(TimeOnly time) => time.Ticks % TimeSpan.TicksPerMinute == 0;
}
