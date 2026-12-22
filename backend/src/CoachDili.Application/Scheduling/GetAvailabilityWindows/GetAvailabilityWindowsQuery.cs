using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Scheduling.GetAvailabilityWindows;

/// <summary>The trainer's availability windows minus time off, for the calendar (appointments are not subtracted).</summary>
/// <param name="From">First day (practice time zone).</param>
/// <param name="To">Last day (practice time zone), inclusive.</param>
public sealed record GetAvailabilityWindowsQuery(DateOnly? From, DateOnly? To) : IQuery<IReadOnlyList<AvailabilityWindowDto>>;
