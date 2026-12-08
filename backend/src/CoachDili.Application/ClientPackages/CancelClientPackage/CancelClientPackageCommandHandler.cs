using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.ClientPackages.CancelClientPackage;

internal sealed class CancelClientPackageCommandHandler(IAppDbContext db, TimeProvider clock)
    : ICommandHandler<CancelClientPackageCommand>
{
    public async Task<Result> Handle(CancelClientPackageCommand command, CancellationToken cancellationToken)
    {
        var id = ClientPackageId.From(command.ClientPackageId);
        var clientPackage = await db.ClientPackages.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (clientPackage is null)
        {
            return ClientPackageErrors.NotFound(command.ClientPackageId);
        }

        if (clientPackage.Version != command.Version)
        {
            return CommonErrors.ConcurrencyConflict;
        }

        var now = clock.GetUtcNow();
        var hasFutureScheduledAppointments = await db.Appointments.AnyAsync(
            a => a.ClientPackageId == id && a.Status == AppointmentStatus.Scheduled && a.Start > now,
            cancellationToken);
        return clientPackage.Cancel(hasFutureScheduledAppointments, now);
    }
}
