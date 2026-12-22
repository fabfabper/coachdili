using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Scheduling.GetAvailabilityWindows;

internal sealed class GetAvailabilityWindowsQueryHandler(IAppDbContext db, ISettingsProvider settingsProvider)
    : IQueryHandler<GetAvailabilityWindowsQuery, IReadOnlyList<AvailabilityWindowDto>>
{
    public async Task<Result<IReadOnlyList<AvailabilityWindowDto>>> Handle(
        GetAvailabilityWindowsQuery query,
        CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(settings.Practice.TimeZone);
        var from = settings.StartOfDay(query.From!.Value);
        var to = settings.StartOfDay(query.To!.Value.AddDays(1));

        var availability = await db.WeeklyAvailability.AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw SchedulingQueries.AvailabilityMissing();
        var timeOffs = await db.TimeOffs.AsNoTracking()
            .Where(t => t.Start < to && t.End > from)
            .ToListAsync(cancellationToken);

        IReadOnlyList<AvailabilityWindowDto> windows =
        [
            .. AvailabilityWindows.Calculate(query.From.Value, query.To.Value, timeZone, availability.Rules, timeOffs)
                .Select(w => new AvailabilityWindowDto(w.Start, w.End)),
        ];
        return Result.Success(windows);
    }
}
