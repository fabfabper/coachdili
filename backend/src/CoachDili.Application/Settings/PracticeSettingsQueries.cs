using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Settings;

internal static class PracticeSettingsQueries
{
    /// <summary>The settings row is created on startup; its absence is a deployment error, not a user error.</summary>
    public static InvalidOperationException Missing() =>
        new("The practice settings row is missing. It is created on startup by the settings seeder.");
}

public static class SettingsValidationCodes
{
    public const string Required = "Common.Required";
}
