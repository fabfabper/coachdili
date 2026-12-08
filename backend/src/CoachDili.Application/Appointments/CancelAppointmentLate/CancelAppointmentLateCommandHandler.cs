using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Appointments.CancelAppointmentLate;

internal sealed class CancelAppointmentLateCommandHandler(IAppDbContext db, TimeProvider clock)
    : ICommandHandler<CancelAppointmentLateCommand>
{
    public async Task<Result> Handle(CancelAppointmentLateCommand command, CancellationToken cancellationToken)
    {
        var found = await db.FindForUpdateAsync(command.AppointmentId, command.Version, cancellationToken);
        return found.IsFailure ? found : found.Value.CancelLate(command.Reason, clock.GetUtcNow());
    }
}
