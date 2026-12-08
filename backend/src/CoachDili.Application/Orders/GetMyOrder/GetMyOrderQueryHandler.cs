using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Common;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Orders.GetMyOrder;

internal sealed class GetMyOrderQueryHandler(IAppDbContext db, ICurrentUser currentUser) : IQueryHandler<GetMyOrderQuery, MyOrderDto>
{
    public async Task<Result<MyOrderDto>> Handle(GetMyOrderQuery query, CancellationToken cancellationToken)
    {
        var id = OrderId.From(query.OrderId);
        var clientId = currentUser.ClientId is { } raw ? ClientId.From(raw) : (ClientId?)null;

        // Orders of other clients are reported as not found.
        var order = await db.Orders
            .AsNoTracking()
            .Where(o => o.Id == id && o.ClientId == clientId)
            .Select(o => new MyOrderDto(
                o.Id.Value,
                o.Purpose,
                o.ProductName,
                new MoneyDto(o.Amount.Amount, o.Amount.Currency),
                o.Status,
                o.CreatedAt,
                o.ExpiresAt,
                o.PaidAt,
                db.ClientPackages.Where(p => p.OrderId == o.Id).Select(p => (Guid?)p.Id.Value).FirstOrDefault(),
                o.AppointmentId == null ? null : o.AppointmentId.Value.Value,
                db.Appointments.Where(a => a.Id == o.AppointmentId).Select(a => (AppointmentStatus?)a.Status).FirstOrDefault()))
            .SingleOrDefaultAsync(cancellationToken);

        return order is null ? OrderErrors.NotFound(query.OrderId) : order;
    }
}
