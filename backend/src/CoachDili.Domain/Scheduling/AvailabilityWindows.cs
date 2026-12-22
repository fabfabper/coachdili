namespace CoachDili.Domain.Scheduling;

/// <summary>A concrete period in which the trainer is available (UTC, end exclusive).</summary>
public sealed record AvailabilityWindow(DateTimeOffset Start, DateTimeOffset End);

/// <summary>
/// Turns the weekly availability into concrete windows for a range of days, minus time off (docs/domain.md §4.7).
/// Appointments are not subtracted: the trainer calendar shows them on top of the windows.
/// </summary>
public static class AvailabilityWindows
{
    /// <param name="from">First day (practice time zone).</param>
    /// <param name="to">Last day (practice time zone), inclusive.</param>
    public static IReadOnlyList<AvailabilityWindow> Calculate(
        DateOnly from,
        DateOnly to,
        TimeZoneInfo timeZone,
        IEnumerable<AvailabilityRule> rules,
        IEnumerable<TimeOff> timeOffs)
    {
        var ruleList = rules.ToList();
        var timeOffList = timeOffs.OrderBy(t => t.Start).ToList();
        var windows = new List<AvailabilityWindow>();

        for (var date = from; date <= to; date = date.AddDays(1))
        {
            foreach (var rule in ruleList.Where(r => r.DayOfWeek == date.DayOfWeek).OrderBy(r => r.StartTime))
            {
                var start = WallClock.ToInstant(date, rule.StartTime, timeZone);
                var end = WallClock.ToInstant(date, rule.EndTime, timeZone);
                foreach (var timeOff in timeOffList.Where(t => t.Overlaps(start, end)))
                {
                    if (timeOff.Start > start)
                    {
                        windows.Add(new AvailabilityWindow(start, timeOff.Start));
                    }

                    start = timeOff.End > start ? timeOff.End : start;
                }

                if (start < end)
                {
                    windows.Add(new AvailabilityWindow(start, end));
                }
            }
        }

        return windows;
    }
}
