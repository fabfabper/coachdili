using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Appointments.RescheduleAppointment;

internal sealed class RescheduleAppointmentCommandHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : ICommandHandler<RescheduleAppointmentCommand>
{
    public async Task<Result> Handle(RescheduleAppointmentCommand command, CancellationToken cancellationToken)
    {
        var found = await db.FindForUpdateAsync(command.AppointmentId, command.Version, cancellationToken);
        if (found.IsFailure)
        {
            return found;
        }

        var appointment = found.Value;
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var clientPackage = await db.FindPackageAsync(appointment, cancellationToken);
        var rescheduled = appointment.Reschedule(command.Start, settings.Today(command.Start), clientPackage);
        if (rescheduled.IsFailure)
        {
            return rescheduled;
        }

        return await db.CheckTrainerBookingAsync(
            settings, appointment.Start, appointment.End, clock.GetUtcNow(), appointment.Id, command.AllowRuleOverride, cancellationToken);
    }
}
