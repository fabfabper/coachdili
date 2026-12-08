using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Packages;

public readonly record struct PackageId(Guid Value) : IStronglyTypedId<PackageId>
{
    public static PackageId New() => new(Guid.CreateVersion7());

    public static PackageId From(Guid value) => new(value);
}
