using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Scheduling.GetSlots;

/// <summary>
/// Trainer view of the free slots: availability − time off − appointments (+ buffer), from now on. The client rules
/// (lead time, horizon) do not apply to the trainer.
/// </summary>
/// <param name="From">First day (practice time zone).</param>
/// <param name="To">Last day (practice time zone), inclusive.</param>
public sealed record GetSlotsQuery(DateOnly? From, DateOnly? To, int DurationMinutes) : IQuery<IReadOnlyList<SlotDto>>;
