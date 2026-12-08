using CoachDili.Application.Abstractions.Data;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments;

public static class AppointmentSlotChecks
{
    /// <summary>
    /// Checks the no-overlap and buffer rule for <c>[start, end)</c> against the stored appointments
    /// (<see cref="AppointmentConflicts"/>). Payment holds near the period whose expiry has passed are ended here:
    /// they no longer block, but the database constraint would still reject an overlapping booking until the hold
    /// expiry job runs. Call it before adding or moving the appointment; changes are saved by the command (EF Core
    /// writes modified rows of a table before added ones, so the hold is ended before the new booking is inserted).
    /// </summary>
    /// <param name="buffer"><c>Scheduling.BufferMinutes</c>.</param>
    /// <param name="ignore">The appointment being moved, if any.</param>
    public static async Task<Result> CheckSlotAsync(
        this IAppDbContext db,
        DateTimeOffset start,
        DateTimeOffset end,
        TimeSpan buffer,
        DateTimeOffset now,
        AppointmentId? ignore,
        CancellationToken cancellationToken)
    {
        var from = start - buffer;
        var to = end + buffer;
        var nearby = await db.Appointments
            .Where(a => (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.PendingPayment)
                && a.Start < to
                && a.End > from)
            .ToListAsync(cancellationToken);

        foreach (var staleHold in nearby.Where(a => a.Status == AppointmentStatus.PendingPayment && !a.IsBlocking(now)))
        {
            staleHold.ExpireHold();
        }

        return AppointmentConflicts.Check(nearby, start, end, buffer, now, ignore);
    }
}
