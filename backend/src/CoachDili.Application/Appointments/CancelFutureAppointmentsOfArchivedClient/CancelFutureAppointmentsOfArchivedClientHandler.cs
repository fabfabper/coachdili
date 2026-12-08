using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients.Events;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.CancelFutureAppointmentsOfArchivedClient;

/// <summary>
/// Archiving a client cancels their future appointments (docs/domain.md §4.1): scheduled ones are cancelled by the
/// trainer, which releases their credits, and payment holds are ended.
/// </summary>
internal sealed class CancelFutureAppointmentsOfArchivedClientHandler(IAppDbContext db, TimeProvider clock)
    : IDomainEventHandler<ClientArchived>
{
    public async Task Handle(ClientArchived domainEvent, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var appointments = await db.Appointments
            .Where(a => a.ClientId == domainEvent.ClientId
                && a.Start > now
                && (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.PendingPayment))
            .ToListAsync(cancellationToken);

        var packageIds = appointments.Where(a => a.ClientPackageId is not null).Select(a => a.ClientPackageId!.Value).Distinct().ToList();
        var packages = await db.ClientPackages.Where(p => packageIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);

        foreach (var appointment in appointments)
        {
            var result = appointment.Status == AppointmentStatus.PendingPayment
                ? appointment.ExpireHold()
                : appointment.Cancel(
                    AppointmentParty.Trainer,
                    reason: null,
                    now,
                    deadline: TimeSpan.Zero,
                    appointment.ClientPackageId is { } packageId ? packages[packageId] : null);

            if (result.IsFailure)
            {
                throw new InvalidOperationException($"Appointment {appointment.Id.Value} could not be cancelled: {result.Error.Code}.");
            }
        }
    }
}
