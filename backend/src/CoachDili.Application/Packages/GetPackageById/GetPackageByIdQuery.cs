using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Packages.GetPackageById;

public sealed record GetPackageByIdQuery(Guid PackageId) : IQuery<PackageDto>;
