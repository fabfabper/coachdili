using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Common;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Orders.GetOrders;

internal sealed class GetOrdersQueryHandler(IAppDbContext db, ISettingsProvider settingsProvider)
    : IQueryHandler<GetOrdersQuery, PagedList<OrderListItemDto>>
{
    public async Task<Result<PagedList<OrderListItemDto>>> Handle(GetOrdersQuery query, CancellationToken cancellationToken)
    {
        var orders = db.Orders.AsNoTracking();

        if (query.Status is { } status)
        {
            orders = orders.Where(o => o.Status == status);
        }

        if (query.ClientId is { } rawClientId)
        {
            var clientId = ClientId.From(rawClientId);
            orders = orders.Where(o => o.ClientId == clientId);
        }

        if (query.From is not null || query.To is not null)
        {
            var settings = await settingsProvider.GetAsync(cancellationToken);
            if (query.From is { } from)
            {
                var start = settings.StartOfDay(from);
                orders = orders.Where(o => o.CreatedAt >= start);
            }

            if (query.To is { } to)
            {
                var end = settings.StartOfDay(to.AddDays(1));
                orders = orders.Where(o => o.CreatedAt < end);
            }
        }

        var items = orders
            .OrderByDescending(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Join(
                db.Clients,
                o => o.ClientId,
                c => c.Id,
                (o, c) => new OrderListItemDto(
                    o.Id.Value,
                    c.Id.Value,
                    c.FirstName,
                    c.LastName,
                    o.Purpose,
                    o.ProductName,
                    new MoneyDto(o.Amount.Amount, o.Amount.Currency),
                    o.Status,
                    o.CreatedAt,
                    o.ExpiresAt,
                    o.PaidAt));

        return await items.ToPagedListAsync(query.Page, query.PageSize, cancellationToken);
    }
}
