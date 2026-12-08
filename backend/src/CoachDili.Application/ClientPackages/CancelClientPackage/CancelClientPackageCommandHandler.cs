using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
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

        // Appointments arrive with M4-2, which must replace this with a query for future Scheduled appointments.
        const bool hasFutureScheduledAppointments = false;
        return clientPackage.Cancel(hasFutureScheduledAppointments, clock.GetUtcNow());
    }
}
