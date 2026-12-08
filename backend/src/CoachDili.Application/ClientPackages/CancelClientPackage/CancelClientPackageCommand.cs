using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.ClientPackages.CancelClientPackage;

public sealed record CancelClientPackageCommand(Guid ClientPackageId, uint Version) : ICommand;
