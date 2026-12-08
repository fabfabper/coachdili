using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.ClientPackages.ExtendClientPackage;

/// <param name="ValidUntil">New last valid day (practice time zone); must be later than the current one.</param>
public sealed record ExtendClientPackageCommand(Guid ClientPackageId, DateOnly ValidUntil, uint Version) : ICommand;
