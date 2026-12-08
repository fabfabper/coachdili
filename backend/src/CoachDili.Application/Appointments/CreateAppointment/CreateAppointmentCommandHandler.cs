using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.CreateAppointment;

internal sealed class CreateAppointmentCommandHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : ICommandHandler<CreateAppointmentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateAppointmentCommand command, CancellationToken cancellationToken)
    {
        var clientId = ClientId.From(command.ClientId);
        var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == clientId, cancellationToken);
        if (client is null)
        {
            return ClientErrors.NotFound(command.ClientId);
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var startDate = settings.Today(command.Start);

        ClientPackage? clientPackage = null;
        if (command.ClientPackageId is { } rawPackageId)
        {
            var packageId = ClientPackageId.From(rawPackageId);
            clientPackage = await db.ClientPackages.SingleOrDefaultAsync(p => p.Id == packageId && p.ClientId == clientId, cancellationToken);
            if (clientPackage is null)
            {
                return ClientPackageErrors.NotFound(rawPackageId);
            }
        }
        else if (!command.WithoutPackage)
        {
            var candidates = await db.ClientPackages
                .Where(p => p.ClientId == clientId && p.CancelledAt == null && p.UsedCredits < p.SessionCount)
                .ToListAsync(cancellationToken);
            clientPackage = ClientPackageSelection.SelectFor(candidates, startDate, command.DurationMinutes);
            if (clientPackage is null)
            {
                return AppointmentErrors.NoUsablePackage;
            }
        }

        var created = Appointment.Schedule(
            client, command.Start, command.DurationMinutes, clientPackage, startDate, AppointmentParty.Trainer, command.Location, now);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var appointment = created.Value;
        var allowed = await db.CheckTrainerBookingAsync(
            settings, appointment.Start, appointment.End, now, ignore: null, command.AllowRuleOverride, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        db.Appointments.Add(appointment);
        return appointment.Id.Value;
    }
}
