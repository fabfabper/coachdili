using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Scheduling.UpdateAvailability;

/// <summary>Replaces all availability rules.</summary>
/// <param name="Version">The version that was read; a different stored version → <c>Common.ConcurrencyConflict</c>.</param>
public sealed record UpdateAvailabilityCommand(uint Version, IReadOnlyList<AvailabilityRuleDto> Rules) : ICommand;
