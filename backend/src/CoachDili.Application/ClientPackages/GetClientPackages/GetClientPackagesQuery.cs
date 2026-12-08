using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.ClientPackages.GetClientPackages;

/// <summary>All ClientPackages of a client, newest sale first.</summary>
public sealed record GetClientPackagesQuery(Guid ClientId) : IQuery<IReadOnlyList<ClientPackageDto>>;
