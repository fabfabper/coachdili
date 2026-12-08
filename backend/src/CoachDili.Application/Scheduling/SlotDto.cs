namespace CoachDili.Application.Scheduling;

/// <summary>A bookable period; <paramref name="End"/> is exclusive.</summary>
public sealed record SlotDto(DateTimeOffset Start, DateTimeOffset End);
