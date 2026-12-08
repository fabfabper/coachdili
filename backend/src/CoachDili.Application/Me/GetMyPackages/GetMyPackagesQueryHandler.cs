using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.ClientPackages;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Me.GetMyPackages;

internal sealed class GetMyPackagesQueryHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    ISettingsProvider settingsProvider,
    TimeProvider clock)
    : IQueryHandler<GetMyPackagesQuery, IReadOnlyList<MyPackageDto>>
{
    /// <summary>Upper bound for the unpaged list (far above what one client buys).</summary>
    public const int MaxItems = 500;

    public async Task<Result<IReadOnlyList<MyPackageDto>>> Handle(GetMyPackagesQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.ClientId is not { } rawClientId)
        {
            return ClientErrors.NotFound(Guid.Empty);
        }

        var clientId = ClientId.From(rawClientId);
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var packages = await db.ClientPackages
            .AsNoTracking()
            .Where(p => p.ClientId == clientId)
            .OrderByDescending(p => p.SoldAt)
            .ThenByDescending(p => p.Id)
            .Take(MaxItems)
            .Select(ClientPackageDto.Projection(settings.Today(clock.GetUtcNow()), db.Payments))
            .ToListAsync(cancellationToken);

        return packages.Select(MyPackageDto.From).ToList();
    }
}
