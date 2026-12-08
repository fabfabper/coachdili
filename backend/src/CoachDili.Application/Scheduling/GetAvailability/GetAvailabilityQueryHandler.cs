using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Scheduling.GetAvailability;

internal sealed class GetAvailabilityQueryHandler(IAppDbContext db) : IQueryHandler<GetAvailabilityQuery, AvailabilityDto>
{
    public async Task<Result<AvailabilityDto>> Handle(GetAvailabilityQuery query, CancellationToken cancellationToken)
    {
        // The rules are one jsonb value, so the whole (single) row is loaded instead of projected.
        var availability = await db.WeeklyAvailability.AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw SchedulingQueries.AvailabilityMissing();
        return AvailabilityDto.From(availability);
    }
}
