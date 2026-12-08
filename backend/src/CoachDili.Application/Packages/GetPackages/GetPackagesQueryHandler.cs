using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Packages.GetPackages;

internal sealed class GetPackagesQueryHandler(IAppDbContext db) : IQueryHandler<GetPackagesQuery, IReadOnlyList<PackageDto>>
{
    /// <summary>Upper bound for the unpaged list (far above any realistic catalog).</summary>
    public const int MaxItems = 500;

    public async Task<Result<IReadOnlyList<PackageDto>>> Handle(GetPackagesQuery query, CancellationToken cancellationToken)
    {
        var packages = db.Packages.AsNoTracking();

        packages = query.Status switch
        {
            PackageStatusFilter.Active => packages.Where(p => p.IsActive),
            PackageStatusFilter.Inactive => packages.Where(p => !p.IsActive),
            _ => packages,
        };

        var items = await packages
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Take(MaxItems)
            .Select(PackageDto.Projection)
            .ToListAsync(cancellationToken);

        return items;
    }
}
