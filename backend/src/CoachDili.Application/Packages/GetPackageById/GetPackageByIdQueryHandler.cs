using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Packages.GetPackageById;

internal sealed class GetPackageByIdQueryHandler(IAppDbContext db) : IQueryHandler<GetPackageByIdQuery, PackageDto>
{
    public async Task<Result<PackageDto>> Handle(GetPackageByIdQuery query, CancellationToken cancellationToken)
    {
        var id = PackageId.From(query.PackageId);
        var package = await db.Packages
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(PackageDto.Projection)
            .SingleOrDefaultAsync(cancellationToken);

        return package is null ? PackageErrors.NotFound(query.PackageId) : package;
    }
}
