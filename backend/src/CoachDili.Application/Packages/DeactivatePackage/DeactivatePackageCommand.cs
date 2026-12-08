using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Packages.DeactivatePackage;

public sealed record DeactivatePackageCommand(Guid PackageId) : ICommand;
