using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.BookAppointment;

internal sealed class BookAppointmentCommandHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    ISettingsProvider settingsProvider,
    TimeProvider clock)
    : ICommandHandler<BookAppointmentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(BookAppointmentCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.ClientId is not { } rawClientId)
        {
            return ClientErrors.NotFound(Guid.Empty);
        }

        var clientId = ClientId.From(rawClientId);
        var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == clientId, cancellationToken);
        if (client is null)
        {
            return ClientErrors.NotFound(rawClientId);
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var startDate = settings.Today(command.Start);

        ClientPackage? clientPackage;
        if (command.ClientPackageId is { } rawPackageId)
        {
            var packageId = ClientPackageId.From(rawPackageId);
            clientPackage = await db.ClientPackages.SingleOrDefaultAsync(p => p.Id == packageId && p.ClientId == clientId, cancellationToken);
            if (clientPackage is null)
            {
                return ClientPackageErrors.NotFound(rawPackageId);
            }
        }
        else
        {
            var candidates = await db.ClientPackages
                .Where(p => p.ClientId == clientId && p.CancelledAt == null && p.UsedCredits < p.SessionCount)
                .ToListAsync(cancellationToken);
            var durations = candidates.Select(p => p.SessionDurationMinutes).Distinct().ToList();
            clientPackage = durations
                .Select(duration => ClientPackageSelection.SelectFor(candidates, startDate, duration))
                .OfType<ClientPackage>()
                .OrderBy(p => p.ValidUntil is null)
                .ThenBy(p => p.ValidUntil)
                .ThenBy(p => p.SoldAt)
                .FirstOrDefault();
            if (clientPackage is null)
            {
                return AppointmentErrors.NoUsablePackage;
            }
        }

        var created = Appointment.Schedule(
            client, command.Start, clientPackage.SessionDurationMinutes, clientPackage, startDate, AppointmentParty.Client, location: null, now);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var appointment = created.Value;
        var allowed = await db.CheckClientBookingAsync(
            settings, clientId, appointment.Start, appointment.DurationMinutes, now, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        db.Appointments.Add(appointment);
        return appointment.Id.Value;
    }
}
