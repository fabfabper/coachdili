using CoachDili.Domain.Scheduling;

namespace CoachDili.Application.Scheduling;

/// <summary>The weekly availability with its concurrency <paramref name="Version"/>.</summary>
/// <param name="Rules">Sorted by day (Monday first), then start time.</param>
public sealed record AvailabilityDto(uint Version, IReadOnlyList<AvailabilityRuleDto> Rules)
{
    internal static AvailabilityDto From(WeeklyAvailability availability) => new(
        availability.Version,
        [.. availability.Rules.Select(r => new AvailabilityRuleDto(r.DayOfWeek, r.StartTime, r.EndTime))]);
}

/// <summary>A weekly window in the practice time zone; <paramref name="EndTime"/> is exclusive.</summary>
public sealed record AvailabilityRuleDto(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);
