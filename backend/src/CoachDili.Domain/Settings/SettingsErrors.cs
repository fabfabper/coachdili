using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Settings;

/// <summary>Field error codes of practice settings (used in <see cref="ValidationError"/> entries).</summary>
public static class SettingsErrors
{
    public const string NameRequired = "Settings.NameRequired";
    public const string NameTooLong = "Settings.NameTooLong";
    public const string TimeZoneInvalid = "Settings.TimeZoneInvalid";
    public const string CurrencyUnsupported = "Settings.CurrencyUnsupported";
    public const string CurrencyLocked = "Settings.CurrencyLocked";
    public const string LanguageInvalid = "Settings.LanguageInvalid";
    public const string OutOfRange = "Settings.OutOfRange";
    public const string BufferNotMultipleOfFive = "Settings.BufferNotMultipleOfFive";
    public const string SlotGranularityInvalid = "Settings.SlotGranularityInvalid";
}
