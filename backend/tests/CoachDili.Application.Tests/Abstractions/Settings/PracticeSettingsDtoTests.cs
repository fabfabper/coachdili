using CoachDili.Application.Abstractions.Settings;
using Shouldly;

namespace CoachDili.Application.Tests.Abstractions.Settings;

public sealed class PracticeSettingsDtoTests
{
    private static readonly PracticeSettingsDto _settings = new(
        new PracticeInfoDto("Studio", null, "Europe/Zurich", "CHF", "de"),
        new SchedulingSettingsDto(24, 24, 56, 15, 30, 4, true),
        new PaymentSettingsDto(true, 30),
        new NotificationSettingsDto(false, null));

    [Theory]
    [InlineData("2026-01-15", "2026-01-14T23:00:00Z")]
    [InlineData("2026-03-29", "2026-03-28T23:00:00Z")] // DST starts at 02:00 that day, after midnight.
    [InlineData("2026-03-30", "2026-03-29T22:00:00Z")]
    [InlineData("2026-07-01", "2026-06-30T22:00:00Z")]
    public void StartOfDay_IsLocalMidnightInUtc(string date, string expectedUtc)
    {
        var start = _settings.StartOfDay(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture));

        start.ShouldBe(DateTimeOffset.Parse(expectedUtc, System.Globalization.CultureInfo.InvariantCulture));
        start.Offset.ShouldBe(TimeSpan.Zero);
    }
}
