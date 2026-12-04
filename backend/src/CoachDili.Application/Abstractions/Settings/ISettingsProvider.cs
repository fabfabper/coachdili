namespace CoachDili.Application.Abstractions.Settings;

/// <summary>Cached read access to the practice settings for handlers (docs/settings.md §4).</summary>
public interface ISettingsProvider
{
    Task<PracticeSettingsDto> GetAsync(CancellationToken cancellationToken);

    /// <summary>Drops the cached snapshot; the next <see cref="GetAsync"/> reads the database.</summary>
    Task InvalidateAsync(CancellationToken cancellationToken);
}
