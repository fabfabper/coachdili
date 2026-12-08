using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Scheduling.GetTimeOffs;

internal sealed class GetTimeOffsQueryHandler(IAppDbContext db, TimeProvider clock)
    : IQueryHandler<GetTimeOffsQuery, PagedList<TimeOffDto>>
{
    public async Task<Result<PagedList<TimeOffDto>>> Handle(GetTimeOffsQuery query, CancellationToken cancellationToken)
    {
        var timeOffs = db.TimeOffs.AsNoTracking();
        if (!query.IncludePast)
        {
            var now = clock.GetUtcNow();
            timeOffs = timeOffs.Where(t => t.End > now);
        }

        return await timeOffs
            .OrderBy(t => t.Start)
            .ThenBy(t => t.Id)
            .Select(TimeOffDto.Projection)
            .ToPagedListAsync(query.Page, query.PageSize, cancellationToken);
    }
}
