using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Packages;

public readonly record struct ClientPackageId(Guid Value) : IStronglyTypedId<ClientPackageId>
{
    public static ClientPackageId New() => new(Guid.CreateVersion7());

    public static ClientPackageId From(Guid value) => new(value);
}
