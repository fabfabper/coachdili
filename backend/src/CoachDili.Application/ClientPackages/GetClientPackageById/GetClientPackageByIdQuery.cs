using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.ClientPackages.GetClientPackageById;

public sealed record GetClientPackageByIdQuery(Guid ClientPackageId) : IQuery<ClientPackageDto>;
