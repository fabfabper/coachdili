namespace CoachDili.Application.Scheduling;

/// <summary>A period in which the trainer is available; <paramref name="End"/> is exclusive.</summary>
public sealed record AvailabilityWindowDto(DateTimeOffset Start, DateTimeOffset End);
