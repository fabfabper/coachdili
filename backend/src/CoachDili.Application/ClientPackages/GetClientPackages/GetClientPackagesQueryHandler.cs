using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.ClientPackages.GetClientPackages;

internal sealed class GetClientPackagesQueryHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : IQueryHandler<GetClientPackagesQuery, IReadOnlyList<ClientPackageDto>>
{
    /// <summary>Upper bound for the unpaged list (far above what one client buys).</summary>
    public const int MaxItems = 500;

    public async Task<Result<IReadOnlyList<ClientPackageDto>>> Handle(GetClientPackagesQuery query, CancellationToken cancellationToken)
    {
        var clientId = ClientId.From(query.ClientId);
        if (!await db.Clients.AnyAsync(c => c.Id == clientId, cancellationToken))
        {
            return ClientErrors.NotFound(query.ClientId);
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var items = await db.ClientPackages
            .AsNoTracking()
            .Where(p => p.ClientId == clientId)
            .OrderByDescending(p => p.SoldAt)
            .ThenByDescending(p => p.Id)
            .Take(MaxItems)
            .Select(ClientPackageDto.Projection(settings.Today(clock.GetUtcNow()), db.Payments))
            .ToListAsync(cancellationToken);

        return items;
    }
}
