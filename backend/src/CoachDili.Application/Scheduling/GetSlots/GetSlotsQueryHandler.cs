using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Scheduling;

namespace CoachDili.Application.Scheduling.GetSlots;

internal sealed class GetSlotsQueryHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : IQueryHandler<GetSlotsQuery, IReadOnlyList<SlotDto>>
{
    public async Task<Result<IReadOnlyList<SlotDto>>> Handle(GetSlotsQuery query, CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var request = new SlotRequest(
            query.From!.Value,
            query.To!.Value,
            query.DurationMinutes,
            settings.Scheduling.SlotGranularityMinutes,
            TimeSpan.FromMinutes(settings.Scheduling.BufferMinutes),
            EarliestStart: now);

        var slots = await db.CalculateSlotsAsync(settings, request, now, cancellationToken);
        return Result.Success(slots);
    }
}
