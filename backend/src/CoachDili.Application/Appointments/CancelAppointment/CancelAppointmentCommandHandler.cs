using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;

namespace CoachDili.Application.Appointments.CancelAppointment;

internal sealed class CancelAppointmentCommandHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : ICommandHandler<CancelAppointmentCommand>
{
    public async Task<Result> Handle(CancelAppointmentCommand command, CancellationToken cancellationToken)
    {
        var found = await db.FindForUpdateAsync(command.AppointmentId, command.Version, cancellationToken);
        if (found.IsFailure)
        {
            return found;
        }

        var appointment = found.Value;
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var clientPackage = await db.FindPackageAsync(appointment, cancellationToken);
        return appointment.Cancel(
            AppointmentParty.Trainer,
            command.Reason,
            clock.GetUtcNow(),
            TimeSpan.FromHours(settings.Scheduling.CancellationDeadlineHours),
            clientPackage);
    }
}
