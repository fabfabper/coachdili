using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Packages.GetPackages;

public enum PackageStatusFilter
{
    All,
    Active,
    Inactive,
}

/// <summary>All products ordered by <c>SortOrder</c>, then name. Not paged: the catalog of one practice is small.</summary>
public sealed record GetPackagesQuery(PackageStatusFilter Status = PackageStatusFilter.All) : IQuery<IReadOnlyList<PackageDto>>;
