using System.Globalization;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Scheduling;
using Shouldly;

namespace CoachDili.Domain.Tests.Scheduling;

public sealed class AvailabilityCheckTests
{
    private static readonly TimeZoneInfo _zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    // Monday 2027-07-12, summer (UTC+2). Window 08:00–12:00 local = 06:00–10:00 UTC.
    private static readonly DateOnly _monday = new(2027, 7, 12);
    private static readonly AvailabilityRule[] _rules =
        [AvailabilityRule.Create(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(12, 0)).Value];

    [Theory]
    [InlineData("06:00", "07:00", null)]
    [InlineData("09:00", "10:00", null)]
    [InlineData("05:30", "06:30", "Appointments.OutsideAvailability")]
    [InlineData("09:30", "10:30", "Appointments.OutsideAvailability")]
    public void Check_MustLieFullyWithinAWindow(string start, string end, string? expectedCode)
    {
        var result = AvailabilityCheck.Check(At(start), At(end), _zurich, _rules, []);

        (result.IsSuccess ? null : result.Error.Code).ShouldBe(expectedCode);
    }

    [Fact]
    public void Check_OtherWeekday_IsOutsideAvailability()
    {
        var tuesday = At("06:00").AddDays(1);

        AvailabilityCheck.Check(tuesday, tuesday.AddHours(1), _zurich, _rules, []).Error.ShouldBe(AppointmentErrors.OutsideAvailability);
    }

    [Fact]
    public void Check_OverlappingTimeOff_Fails()
    {
        var timeOff = TimeOff.Create(At("06:30"), At("06:45"), null).Value;

        AvailabilityCheck.Check(At("06:00"), At("07:00"), _zurich, _rules, [timeOff]).Error.ShouldBe(AppointmentErrors.DuringTimeOff);
    }

    private static DateTimeOffset At(string utcTime) =>
        new(_monday.ToDateTime(TimeOnly.Parse(utcTime, CultureInfo.InvariantCulture)), TimeSpan.Zero);
}
