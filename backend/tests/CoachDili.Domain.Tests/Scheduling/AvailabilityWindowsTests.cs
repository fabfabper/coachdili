using System.Globalization;
using CoachDili.Domain.Scheduling;
using Shouldly;

namespace CoachDili.Domain.Tests.Scheduling;

public sealed class AvailabilityWindowsTests
{
    private static readonly TimeZoneInfo _zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    // Monday 2027-01-11 (winter, UTC+1).
    private static readonly DateOnly _monday = new(2027, 1, 11);

    [Fact]
    public void Calculate_RulesOfTheWeekday_BecomeWindowsInUtc()
    {
        var windows = AvailabilityWindows.Calculate(
            _monday,
            _monday.AddDays(1),
            _zurich,
            [Rule(DayOfWeek.Tuesday, "14:00", "18:00"), Rule(DayOfWeek.Monday, "08:00", "12:00")],
            []);

        Ranges(windows).ShouldBe(["2027-01-11 07:00–11:00", "2027-01-12 13:00–17:00"]);
    }

    [Fact]
    public void Calculate_TimeOff_IsCutOutOfTheWindows()
    {
        TimeOff[] timeOffs =
        [
            TimeOff.Create(At("08:00"), At("08:30"), null).Value,
            TimeOff.Create(At("10:30"), At("12:00"), null).Value,
        ];

        var windows = AvailabilityWindows.Calculate(_monday, _monday, _zurich, [Rule(DayOfWeek.Monday, "08:00", "12:00")], timeOffs);

        Ranges(windows).ShouldBe(["2027-01-11 07:00–08:00", "2027-01-11 08:30–10:30"]);
    }

    [Fact]
    public void Calculate_TimeOffCoveringTheDay_LeavesNoWindow()
    {
        var timeOff = TimeOff.Create(At("00:00"), At("23:00"), null).Value;

        AvailabilityWindows.Calculate(_monday, _monday, _zurich, [Rule(DayOfWeek.Monday, "08:00", "12:00")], [timeOff])
            .ShouldBeEmpty();
    }

    private static AvailabilityRule Rule(DayOfWeek day, string start, string end) =>
        AvailabilityRule.Create(day, TimeOnly.Parse(start, CultureInfo.InvariantCulture), TimeOnly.Parse(end, CultureInfo.InvariantCulture)).Value;

    /// <summary>A UTC instant on the Monday.</summary>
    private static DateTimeOffset At(string utcTime) =>
        new(_monday.ToDateTime(TimeOnly.Parse(utcTime, CultureInfo.InvariantCulture)), TimeSpan.Zero);

    private static string[] Ranges(IReadOnlyList<AvailabilityWindow> windows) =>
        [.. windows.Select(w => string.Create(
            CultureInfo.InvariantCulture,
            $"{w.Start.UtcDateTime:yyyy-MM-dd HH:mm}–{w.End.UtcDateTime:HH:mm}"))];
}
