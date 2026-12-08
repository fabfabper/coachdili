namespace CoachDili.Domain.Scheduling;

/// <summary>A bookable period (UTC, end exclusive).</summary>
public sealed record Slot(DateTimeOffset Start, DateTimeOffset End);
