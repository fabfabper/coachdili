using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.GetAppointments;

internal sealed class GetAppointmentsQueryHandler(IAppDbContext db, ISettingsProvider settingsProvider)
    : IQueryHandler<GetAppointmentsQuery, IReadOnlyList<AppointmentDto>>
{
    public async Task<Result<IReadOnlyList<AppointmentDto>>> Handle(GetAppointmentsQuery query, CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var from = settings.StartOfDay(query.From!.Value);
        var to = settings.StartOfDay(query.To!.Value.AddDays(1));

        var appointments = db.Appointments.AsNoTracking()
            .Where(a => a.Status != AppointmentStatus.HoldExpired && a.Start < to && a.End > from);
        if (query.ClientId is { } rawClientId)
        {
            var clientId = ClientId.From(rawClientId);
            appointments = appointments.Where(a => a.ClientId == clientId);
        }

        var items = await appointments
            .OrderBy(a => a.Start)
            .ThenBy(a => a.Id)
            .ToDtos(db)
            .ToListAsync(cancellationToken);
        return items;
    }
}
