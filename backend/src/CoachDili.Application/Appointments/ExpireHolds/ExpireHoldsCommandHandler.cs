using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.ExpireHolds;

internal sealed class ExpireHoldsCommandHandler(IAppDbContext db, TimeProvider clock) : ICommandHandler<ExpireHoldsCommand, int>
{
    public async Task<Result<int>> Handle(ExpireHoldsCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var orders = await db.Orders
            .Where(o => o.Status == OrderStatus.Pending && o.ExpiresAt <= now)
            .OrderBy(o => o.ExpiresAt)
            .Take(command.BatchSize)
            .ToListAsync(cancellationToken);
        foreach (var order in orders)
        {
            order.Expire();
            await db.ReleaseHoldAsync(order, cancellationToken);
        }

        // Holds whose order is already closed (or whose expiry passed before the order's) are ended here.
        var holds = await db.Appointments
            .Where(a => a.Status == AppointmentStatus.PendingPayment && a.HoldExpiresAt <= now)
            .OrderBy(a => a.HoldExpiresAt)
            .Take(command.BatchSize)
            .ToListAsync(cancellationToken);
        var expiredHolds = holds.Count(hold => hold.Status == AppointmentStatus.PendingPayment && hold.ExpireHold().IsSuccess);

        return orders.Count + expiredHolds;
    }
}
