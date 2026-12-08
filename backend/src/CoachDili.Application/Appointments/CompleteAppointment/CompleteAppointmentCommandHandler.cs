using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Appointments.CompleteAppointment;

internal sealed class CompleteAppointmentCommandHandler(IAppDbContext db, TimeProvider clock) : ICommandHandler<CompleteAppointmentCommand>
{
    public async Task<Result> Handle(CompleteAppointmentCommand command, CancellationToken cancellationToken)
    {
        var found = await db.FindForUpdateAsync(command.AppointmentId, command.Version, cancellationToken);
        return found.IsFailure ? found : found.Value.Complete(clock.GetUtcNow());
    }
}
