using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Appointments.MarkAppointmentNoShow;

internal sealed class MarkAppointmentNoShowCommandHandler(IAppDbContext db, TimeProvider clock) : ICommandHandler<MarkAppointmentNoShowCommand>
{
    public async Task<Result> Handle(MarkAppointmentNoShowCommand command, CancellationToken cancellationToken)
    {
        var found = await db.FindForUpdateAsync(command.AppointmentId, command.Version, cancellationToken);
        return found.IsFailure ? found : found.Value.MarkNoShow(clock.GetUtcNow());
    }
}
