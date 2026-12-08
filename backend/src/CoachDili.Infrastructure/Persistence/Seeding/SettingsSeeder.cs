using CoachDili.Domain.Scheduling;
using CoachDili.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Persistence.Seeding;

/// <summary>
/// Creates the practice settings row with the defaults (docs/settings.md §3) and the (empty) weekly availability
/// row if they do not exist.
/// </summary>
internal sealed class SettingsSeeder(AppDbContext db, IOptions<SeedOptions> options)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!await db.PracticeSettings.AnyAsync(cancellationToken))
        {
            db.PracticeSettings.Add(PracticeSettings.CreateDefault(contactEmail: options.Value.TrainerEmail));
        }

        if (!await db.WeeklyAvailability.AnyAsync(cancellationToken))
        {
            db.WeeklyAvailability.Add(WeeklyAvailability.CreateEmpty());
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
