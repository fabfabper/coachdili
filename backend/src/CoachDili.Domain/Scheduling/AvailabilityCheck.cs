using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;

namespace CoachDili.Domain.Scheduling;

/// <summary>Whether a period lies within the trainer's availability (docs/domain.md §5, rule 2).</summary>
public static class AvailabilityCheck
{
    /// <summary>
    /// <see cref="AppointmentErrors.OutsideAvailability"/> unless <c>[start, end)</c> lies fully within one availability
    /// window (of the day it starts on, in <paramref name="timeZone"/>); <see cref="AppointmentErrors.DuringTimeOff"/>
    /// if it overlaps time off.
    /// </summary>
    public static Result Check(
        DateTimeOffset start,
        DateTimeOffset end,
        TimeZoneInfo timeZone,
        IEnumerable<AvailabilityRule> rules,
        IEnumerable<TimeOff> timeOffs)
    {
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, timeZone).DateTime);
        var withinWindow = rules.Any(rule => rule.DayOfWeek == date.DayOfWeek
            && WallClock.ToInstant(date, rule.StartTime, timeZone) <= start
            && end <= WallClock.ToInstant(date, rule.EndTime, timeZone));
        if (!withinWindow)
        {
            return AppointmentErrors.OutsideAvailability;
        }

        return timeOffs.Any(t => t.Overlaps(start, end)) ? AppointmentErrors.DuringTimeOff : Result.Success();
    }
}
