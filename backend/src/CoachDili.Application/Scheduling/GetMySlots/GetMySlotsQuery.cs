using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Scheduling.GetMySlots;

/// <summary>
/// Slots the signed-in client can book (docs/domain.md §5, rules 2–5) either with a credit of
/// <paramref name="ClientPackageId"/> or by paying the single session <paramref name="PackageId"/> — exactly one.
/// </summary>
/// <param name="From">First day (practice time zone).</param>
/// <param name="To">Last day (practice time zone), inclusive.</param>
public sealed record GetMySlotsQuery(DateOnly? From, DateOnly? To, Guid? ClientPackageId, Guid? PackageId)
    : IQuery<IReadOnlyList<SlotDto>>;
