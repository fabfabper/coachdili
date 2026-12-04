using CoachDili.Application.Abstractions.Settings;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoachDili.Infrastructure.Settings;

/// <summary>
/// Settings from the database, cached in memory (one app instance, ADR-0010). Saving settings invalidates the cache
/// (PracticeSettingsChanged); the expiration bounds staleness if a read races with an uncommitted change.
/// </summary>
internal sealed class CachedSettingsProvider(HybridCache cache, AppDbContext db) : ISettingsProvider
{
    private const string _cacheKey = "practice-settings";

    private static readonly HybridCacheEntryOptions _entryOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(5),
        LocalCacheExpiration = TimeSpan.FromMinutes(5),
    };

    public async Task<PracticeSettingsDto> GetAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(_cacheKey, LoadAsync, _entryOptions, cancellationToken: cancellationToken);

    public async Task InvalidateAsync(CancellationToken cancellationToken) =>
        await cache.RemoveAsync(_cacheKey, cancellationToken);

    private async ValueTask<PracticeSettingsDto> LoadAsync(CancellationToken cancellationToken)
    {
        var settings = await db.PracticeSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The practice settings row is missing. It is created on startup by the settings seeder.");
        return PracticeSettingsDto.From(settings);
    }
}
