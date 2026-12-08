using System.Globalization;
using CoachDili.Domain.Common;

namespace CoachDili.Infrastructure.Email.Templates;

internal static class AppointmentTimeFormat
{
    private static readonly CultureInfo _german = CultureInfo.GetCultureInfo("de-CH");
    private static readonly CultureInfo _english = CultureInfo.GetCultureInfo("en-GB");

    /// <summary>E.g. "Montag, 14. Dezember 2026, 09:00–10:00" / "Monday, 14 December 2026, 09:00–10:00" in <paramref name="timeZone"/>.</summary>
    public static string Period(DateTimeOffset start, DateTimeOffset end, string timeZone, Language language)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
        var localStart = TimeZoneInfo.ConvertTime(start, zone);
        var localEnd = TimeZoneInfo.ConvertTime(end, zone);
        return $"{Date(localStart, language)}, {Time(localStart)}–{Time(localEnd)}";
    }

    /// <summary>E.g. "Montag, 14. Dezember 2026, 09:00" in <paramref name="timeZone"/>.</summary>
    public static string Start(DateTimeOffset start, string timeZone, Language language)
    {
        var localStart = TimeZoneInfo.ConvertTime(start, TimeZoneInfo.FindSystemTimeZoneById(timeZone));
        return $"{Date(localStart, language)}, {Time(localStart)}";
    }

    private static string Date(DateTimeOffset local, Language language) => language == Language.En
        ? local.ToString("dddd, d MMMM yyyy", _english)
        : local.ToString("dddd, d. MMMM yyyy", _german);

    private static string Time(DateTimeOffset local) => local.ToString("HH:mm", CultureInfo.InvariantCulture);
}
