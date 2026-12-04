using CoachDili.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Persistence.Seeding;

/// <summary>Creates the practice settings row with the defaults (docs/settings.md §3) if it does not exist.</summary>
internal sealed class SettingsSeeder(AppDbContext db, IOptions<SeedOptions> options)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.PracticeSettings.AnyAsync(cancellationToken))
        {
            return;
        }

        db.PracticeSettings.Add(PracticeSettings.CreateDefault(contactEmail: options.Value.TrainerEmail));
        await db.SaveChangesAsync(cancellationToken);
    }
}
