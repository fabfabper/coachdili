using CoachDili.Domain.Appointments;

namespace CoachDili.Domain.Scheduling;

/// <summary>What to calculate slots for.</summary>
/// <param name="From">First day (practice time zone).</param>
/// <param name="To">Last day (practice time zone), inclusive.</param>
/// <param name="DurationMinutes">Session duration of the package or product.</param>
/// <param name="GranularityMinutes"><c>Scheduling.SlotGranularityMinutes</c>.</param>
/// <param name="Buffer"><c>Scheduling.BufferMinutes</c>.</param>
/// <param name="EarliestStart">E.g. now + <c>Scheduling.MinBookingLeadTimeHours</c>.</param>
/// <param name="LatestStart">E.g. now + <c>Scheduling.MaxBookingHorizonDays</c>; null = no limit.</param>
/// <param name="IsDateAllowed">E.g. the validity of the client's package; null = every day.</param>
public sealed record SlotRequest(
    DateOnly From,
    DateOnly To,
    int DurationMinutes,
    int GranularityMinutes,
    TimeSpan Buffer,
    DateTimeOffset EarliestStart,
    DateTimeOffset? LatestStart = null,
    Func<DateOnly, bool>? IsDateAllowed = null);

/// <summary>
/// Computes bookable slots (docs/domain.md §4.7): availability − time off − blocking appointments (+ buffer).
/// Slots start at the beginning of each availability window and then every <see cref="SlotRequest.GranularityMinutes"/>;
/// a slot must end within its window. Wall-clock times are in the practice time zone: on the day clocks go forward,
/// start times that do not exist are skipped; on the day they go back, repeated start times are used once (the later
/// occurrence). Durations are real elapsed time.
/// </summary>
public static class SlotCalculator
{
    public static IReadOnlyList<Slot> Calculate(
        SlotRequest request,
        TimeZoneInfo timeZone,
        IEnumerable<AvailabilityRule> rules,
        IEnumerable<TimeOff> timeOffs,
        IEnumerable<Appointment> appointments,
        DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(request.DurationMinutes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.GranularityMinutes, 1);

        var ruleList = rules.ToList();
        var timeOffList = timeOffs.ToList();
        var appointmentList = appointments.ToList();
        var duration = TimeSpan.FromMinutes(request.DurationMinutes);
        var slots = new SortedDictionary<DateTimeOffset, Slot>();

        for (var date = request.From; date <= request.To; date = date.AddDays(1))
        {
            if (request.IsDateAllowed is { } isAllowed && !isAllowed(date))
            {
                continue;
            }

            foreach (var rule in ruleList.Where(r => r.DayOfWeek == date.DayOfWeek))
            {
                var windowEnd = ToInstant(date, rule.EndTime, timeZone);
                var firstMinute = (int)rule.StartTime.ToTimeSpan().TotalMinutes;
                var endMinute = (int)rule.EndTime.ToTimeSpan().TotalMinutes;

                for (var minute = firstMinute; minute < endMinute; minute += request.GranularityMinutes)
                {
                    var local = date.ToDateTime(TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(minute)));
                    if (timeZone.IsInvalidTime(local))
                    {
                        continue;
                    }

                    var start = new DateTimeOffset(local, timeZone.GetUtcOffset(local)).ToUniversalTime();
                    var end = start + duration;
                    if (end > windowEnd
                        || start < request.EarliestStart
                        || start > request.LatestStart
                        || timeOffList.Any(t => t.Overlaps(start, end))
                        || AppointmentConflicts.Check(appointmentList, start, end, request.Buffer, now).IsFailure)
                    {
                        continue;
                    }

                    slots.TryAdd(start, new Slot(start, end));
                }
            }
        }

        return [.. slots.Values];
    }

    /// <summary>The instant of a wall-clock time; a time skipped by DST is moved forward by the gap.</summary>
    private static DateTimeOffset ToInstant(DateOnly date, TimeOnly time, TimeZoneInfo timeZone)
    {
        var local = date.ToDateTime(time);
        var offset = timeZone.IsInvalidTime(local)
            ? timeZone.GetUtcOffset(local.AddHours(-3))
            : timeZone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
