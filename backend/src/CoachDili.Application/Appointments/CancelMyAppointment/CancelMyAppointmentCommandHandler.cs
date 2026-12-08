using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.CancelMyAppointment;

internal sealed class CancelMyAppointmentCommandHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    ISettingsProvider settingsProvider,
    TimeProvider clock)
    : ICommandHandler<CancelMyAppointmentCommand>
{
    public async Task<Result> Handle(CancelMyAppointmentCommand command, CancellationToken cancellationToken)
    {
        var id = AppointmentId.From(command.AppointmentId);
        var clientId = currentUser.ClientId is { } rawClientId ? ClientId.From(rawClientId) : (ClientId?)null;
        var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == id && a.ClientId == clientId, cancellationToken);
        if (appointment is null)
        {
            return AppointmentErrors.NotFound(command.AppointmentId);
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var clientPackage = await db.FindPackageAsync(appointment, cancellationToken);
        return appointment.Cancel(
            AppointmentParty.Client,
            command.Reason,
            clock.GetUtcNow(),
            TimeSpan.FromHours(settings.Scheduling.CancellationDeadlineHours),
            clientPackage);
    }
}
