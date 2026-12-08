using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Common;
using CoachDili.Application.Packages.GetPackages;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Me.GetShop;

internal sealed class GetShopQueryHandler(IAppDbContext db, ISettingsProvider settingsProvider) : IQueryHandler<GetShopQuery, IReadOnlyList<ShopItemDto>>
{
    public async Task<Result<IReadOnlyList<ShopItemDto>>> Handle(GetShopQuery query, CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        if (!settings.Payments.OnlinePaymentsEnabled)
        {
            return OrderErrors.OnlinePaymentsDisabled;
        }

        var items = await db.Packages
            .AsNoTracking()
            .Where(p => p.IsActive && p.IsAvailableOnline)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Take(GetPackagesQueryHandler.MaxItems)
            .Select(p => new ShopItemDto(
                p.Id.Value,
                p.Kind,
                p.Name,
                p.Description,
                p.SessionCount,
                p.SessionDurationMinutes,
                new MoneyDto(p.Price.Amount, p.Price.Currency),
                p.ValidityDays))
            .ToListAsync(cancellationToken);

        return items;
    }
}
