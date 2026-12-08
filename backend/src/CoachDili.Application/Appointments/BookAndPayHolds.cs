using CoachDili.Application.Abstractions.Data;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments;

internal static class BookAndPayHolds
{
    /// <summary>Ends the slot hold of a book &amp; pay order that will not be paid (expired, failed or cancelled).</summary>
    public static async Task ReleaseHoldAsync(this IAppDbContext db, Order order, CancellationToken cancellationToken)
    {
        if (order.AppointmentId is not { } appointmentId)
        {
            return;
        }

        var hold = await db.Appointments.SingleAsync(a => a.Id == appointmentId, cancellationToken);
        if (hold.Status == AppointmentStatus.PendingPayment)
        {
            hold.ExpireHold();
        }
    }
}
