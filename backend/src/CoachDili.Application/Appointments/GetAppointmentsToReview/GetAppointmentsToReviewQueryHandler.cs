using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.GetAppointmentsToReview;

internal sealed class GetAppointmentsToReviewQueryHandler(IAppDbContext db, TimeProvider clock)
    : IQueryHandler<GetAppointmentsToReviewQuery, PagedList<AppointmentDto>>
{
    public async Task<Result<PagedList<AppointmentDto>>> Handle(GetAppointmentsToReviewQuery query, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return await db.Appointments.AsNoTracking()
            .Where(a => a.Status == AppointmentStatus.Scheduled && a.Start <= now)
            .OrderBy(a => a.Start)
            .ThenBy(a => a.Id)
            .ToDtos(db)
            .ToPagedListAsync(query.Page, query.PageSize, cancellationToken);
    }
}
