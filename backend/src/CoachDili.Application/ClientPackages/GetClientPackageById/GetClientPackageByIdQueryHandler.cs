using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.ClientPackages.GetClientPackageById;

internal sealed class GetClientPackageByIdQueryHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : IQueryHandler<GetClientPackageByIdQuery, ClientPackageDto>
{
    public async Task<Result<ClientPackageDto>> Handle(GetClientPackageByIdQuery query, CancellationToken cancellationToken)
    {
        var id = ClientPackageId.From(query.ClientPackageId);
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var clientPackage = await db.ClientPackages
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(ClientPackageDto.Projection(settings.Today(clock.GetUtcNow()), db.Payments))
            .SingleOrDefaultAsync(cancellationToken);

        return clientPackage is null ? ClientPackageErrors.NotFound(query.ClientPackageId) : clientPackage;
    }
}
