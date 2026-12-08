using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Packages.ActivatePackage;

public sealed record ActivatePackageCommand(Guid PackageId) : ICommand;
