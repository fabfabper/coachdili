using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Settings.GetPracticeSettings;

// Reads the database (not the cache): the editor needs the current version.
internal sealed class GetPracticeSettingsQueryHandler(IAppDbContext db, ICurrencyUsage currencyUsage)
    : IQueryHandler<GetPracticeSettingsQuery, PracticeSettingsDetailsDto>
{
    public async Task<Result<PracticeSettingsDetailsDto>> Handle(GetPracticeSettingsQuery query, CancellationToken cancellationToken)
    {
        var settings = await db.PracticeSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw PracticeSettingsQueries.Missing();
        var dto = PracticeSettingsDto.From(settings);

        return new PracticeSettingsDetailsDto(
            settings.Version,
            await currencyUsage.IsInUseAsync(cancellationToken),
            dto.Practice,
            dto.Scheduling,
            dto.Payments,
            dto.Notifications);
    }
}
