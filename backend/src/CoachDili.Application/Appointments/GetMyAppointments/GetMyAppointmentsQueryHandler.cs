using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.GetMyAppointments;

internal sealed class GetMyAppointmentsQueryHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    ISettingsProvider settingsProvider,
    TimeProvider clock)
    : IQueryHandler<GetMyAppointmentsQuery, PagedList<MyAppointmentDto>>
{
    public async Task<Result<PagedList<MyAppointmentDto>>> Handle(GetMyAppointmentsQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.ClientId is not { } rawClientId)
        {
            return ClientErrors.NotFound(Guid.Empty);
        }

        var clientId = ClientId.From(rawClientId);
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var deadline = TimeSpan.FromHours(settings.Scheduling.CancellationDeadlineHours);
        var now = clock.GetUtcNow();

        var appointments = db.Appointments.AsNoTracking()
            .Where(a => a.ClientId == clientId && a.Status != AppointmentStatus.HoldExpired);
        appointments = query.Upcoming
            ? appointments
                .Where(a => a.End > now && (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.PendingPayment))
                .OrderBy(a => a.Start)
                .ThenBy(a => a.Id)
            : appointments
                .Where(a => a.End <= now || (a.Status != AppointmentStatus.Scheduled && a.Status != AppointmentStatus.PendingPayment))
                .OrderByDescending(a => a.Start)
                .ThenBy(a => a.Id);

        return await appointments
            .Select(a => new MyAppointmentDto(
                a.Id.Value,
                a.Start,
                a.End,
                a.Status,
                db.ClientPackages.Where(p => p.Id == a.ClientPackageId).Select(p => p.Name).FirstOrDefault(),
                a.Location,
                a.HoldExpiresAt,
                a.Start - deadline,
                a.CancelledAt,
                a.CancelledBy,
                a.CancellationReason))
            .ToPagedListAsync(query.Page, query.PageSize, cancellationToken);
    }
}
