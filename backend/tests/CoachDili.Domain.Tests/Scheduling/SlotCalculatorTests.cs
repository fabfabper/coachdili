using System.Globalization;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Scheduling;
using CoachDili.Domain.Tests.TestUtilities;
using Shouldly;

namespace CoachDili.Domain.Tests.Scheduling;

public sealed class SlotCalculatorTests
{
    private static readonly TimeZoneInfo _zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    // Monday 2027-01-11 (winter, UTC+1) and Monday 2027-07-12 (summer, UTC+2).
    private static readonly DateOnly _winterMonday = new(2027, 1, 11);
    private static readonly DateOnly _summerMonday = new(2027, 7, 12);
    private static readonly DateTimeOffset _now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Calculate_Window_OffersStartsEveryGranularityThatEndWithinTheWindow()
    {
        var slots = Calculate(Request(_winterMonday), [Rule(DayOfWeek.Monday, "08:00", "12:00")]);

        Times(slots).ShouldBe(["07:00", "07:30", "08:00", "08:30", "09:00", "09:30", "10:00"]);
        slots[0].End.ShouldBe(slots[0].Start.AddMinutes(60));
    }

    [Fact]
    public void Calculate_Summer_UsesTheSummerOffset()
    {
        var slots = Calculate(Request(_summerMonday) with { GranularityMinutes = 60 }, [Rule(DayOfWeek.Monday, "08:00", "11:00")]);

        Times(slots).ShouldBe(["06:00", "07:00", "08:00"]);
    }

    [Fact]
    public void Calculate_WindowStartingOffTheGrid_StartsAtTheWindowStart()
    {
        var slots = Calculate(Request(_winterMonday), [Rule(DayOfWeek.Monday, "08:15", "10:15")]);

        Times(slots).ShouldBe(["07:15", "07:45", "08:15"]);
    }

    [Fact]
    public void Calculate_WindowShorterThanTheSession_OffersNothing()
    {
        Calculate(Request(_winterMonday) with { DurationMinutes = 90 }, [Rule(DayOfWeek.Monday, "08:00", "09:00")]).ShouldBeEmpty();
    }

    [Fact]
    public void Calculate_SeveralDaysAndWindows_OnlyMatchingWeekdaysSortedByStart()
    {
        var slots = Calculate(
            Request(_winterMonday, _winterMonday.AddDays(2)) with { GranularityMinutes = 60 },
            [Rule(DayOfWeek.Wednesday, "08:00", "09:00"), Rule(DayOfWeek.Monday, "14:00", "15:00"), Rule(DayOfWeek.Monday, "08:00", "09:00")]);

        slots.Select(s => s.Start).ShouldBe(
        [
            At(_winterMonday, "07:00"),
            At(_winterMonday, "13:00"),
            At(_winterMonday.AddDays(2), "07:00"),
        ]);
    }

    [Fact]
    public void Calculate_TimeOff_RemovesEveryOverlappingSlot()
    {
        var timeOff = TimeOff.Create(At(_winterMonday, "08:00"), At(_winterMonday, "09:00"), null).Value;

        var slots = Calculate(Request(_winterMonday), [Rule(DayOfWeek.Monday, "08:00", "12:00")], [timeOff]);

        Times(slots).ShouldBe(["07:00", "09:00", "09:30", "10:00"]);
    }

    [Fact]
    public void Calculate_ScheduledAppointment_BlocksItsTimePlusTheBuffer()
    {
        var appointment = Scheduled(At(_winterMonday, "08:30"));

        var slots = Calculate(
            Request(_winterMonday) with { Buffer = TimeSpan.FromMinutes(15) },
            [Rule(DayOfWeek.Monday, "08:00", "13:00")],
            appointments: [appointment]);

        // 08:30–09:30 is taken; slots must end by 08:15 or start at 09:45 or later.
        Times(slots).ShouldBe(["07:00", "10:00", "10:30", "11:00"]);
    }

    [Fact]
    public void Calculate_ActiveHoldBlocks_ExpiredHoldDoesNot()
    {
        var holdCreated = At(_winterMonday, "06:00").AddDays(-1);
        var hold = Appointment.HoldForPayment(new ClientBuilder().Build(), At(_winterMonday, "07:00"), 60, holdCreated, TimeSpan.FromMinutes(30)).Value;
        var request = Request(_winterMonday) with { GranularityMinutes = 60 };
        IReadOnlyList<AvailabilityRule> rules = [Rule(DayOfWeek.Monday, "08:00", "10:00")];

        var whileHeld = SlotCalculator.Calculate(request, _zurich, rules, [], [hold], holdCreated.AddMinutes(10));
        var afterExpiry = SlotCalculator.Calculate(request, _zurich, rules, [], [hold], holdCreated.AddMinutes(30));

        Times(whileHeld).ShouldBe(["08:00"]);
        Times(afterExpiry).ShouldBe(["07:00", "08:00"]);
    }

    [Fact]
    public void Calculate_EarliestAndLatestStart_AreInclusiveLimits()
    {
        var request = Request(_winterMonday) with { EarliestStart = At(_winterMonday, "07:30"), LatestStart = At(_winterMonday, "08:30") };

        Times(Calculate(request, [Rule(DayOfWeek.Monday, "08:00", "12:00")])).ShouldBe(["07:30", "08:00", "08:30"]);
    }

    [Fact]
    public void Calculate_DisallowedDates_AreSkipped()
    {
        var request = Request(_winterMonday, _winterMonday.AddDays(7)) with
        {
            GranularityMinutes = 60,
            IsDateAllowed = date => date > _winterMonday,
        };

        var slots = Calculate(request, [Rule(DayOfWeek.Monday, "08:00", "09:00")]);

        slots.Select(s => s.Start).ShouldBe([At(_winterMonday.AddDays(7), "07:00")]);
    }

    [Fact]
    public void Calculate_SpringForwardDay_SkipsNonExistentStartsAndKeepsRealDurations()
    {
        // Sunday 2027-03-28: clocks jump from 02:00 to 03:00 (UTC+1 → UTC+2).
        var day = new DateOnly(2027, 3, 28);

        var slots = Calculate(Request(day), [Rule(DayOfWeek.Sunday, "01:00", "05:00")]);

        slots.Select(s => s.Start.ToString("HH:mm", CultureInfo.InvariantCulture))
            .ShouldBe(["00:00", "00:30", "01:00", "01:30", "02:00"]);
        slots.ShouldAllBe(s => s.End - s.Start == TimeSpan.FromMinutes(60));
    }

    [Fact]
    public void Calculate_SpringForwardDay_NormalHoursUseTheSummerOffset()
    {
        var day = new DateOnly(2027, 3, 28);

        var slots = Calculate(Request(day) with { GranularityMinutes = 60 }, [Rule(DayOfWeek.Sunday, "08:00", "10:00")]);

        slots.Select(s => s.Start).ShouldBe([new DateTimeOffset(2027, 3, 28, 6, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 3, 28, 7, 0, 0, TimeSpan.Zero)]);
    }

    [Fact]
    public void Calculate_FallBackDay_UsesRepeatedTimesOnce()
    {
        // Sunday 2027-10-31: clocks go back from 03:00 to 02:00 (UTC+2 → UTC+1); 02:00–02:59 happens twice.
        var day = new DateOnly(2027, 10, 31);

        var slots = Calculate(Request(day) with { GranularityMinutes = 60 }, [Rule(DayOfWeek.Sunday, "01:00", "04:00")]);

        slots.Select(s => s.Start).ShouldBe(
        [
            new DateTimeOffset(2027, 10, 30, 23, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 10, 31, 1, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 10, 31, 2, 0, 0, TimeSpan.Zero),
        ]);
    }

    [Fact]
    public void Calculate_FallBackDay_NormalHoursUseTheWinterOffset()
    {
        var day = new DateOnly(2027, 10, 31);

        var slots = Calculate(Request(day) with { GranularityMinutes = 60 }, [Rule(DayOfWeek.Sunday, "08:00", "09:00")]);

        slots.Single().Start.ShouldBe(new DateTimeOffset(2027, 10, 31, 7, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Calculate_NoRules_OffersNothing()
    {
        Calculate(Request(_winterMonday, _winterMonday.AddDays(6)), []).ShouldBeEmpty();
    }

    private static SlotRequest Request(DateOnly from, DateOnly? to = null) =>
        new(from, to ?? from, DurationMinutes: 60, GranularityMinutes: 30, Buffer: TimeSpan.Zero, EarliestStart: _now);

    private static IReadOnlyList<Slot> Calculate(
        SlotRequest request,
        IReadOnlyList<AvailabilityRule> rules,
        IReadOnlyList<TimeOff>? timeOffs = null,
        IReadOnlyList<Appointment>? appointments = null) =>
        SlotCalculator.Calculate(request, _zurich, rules, timeOffs ?? [], appointments ?? [], _now);

    private static AvailabilityRule Rule(DayOfWeek day, string start, string end) =>
        AvailabilityRule.Create(day, TimeOnly.Parse(start, CultureInfo.InvariantCulture), TimeOnly.Parse(end, CultureInfo.InvariantCulture)).Value;

    /// <summary>A UTC instant on <paramref name="date"/>.</summary>
    private static DateTimeOffset At(DateOnly date, string utcTime) =>
        new(date.ToDateTime(TimeOnly.Parse(utcTime, CultureInfo.InvariantCulture)), TimeSpan.Zero);

    /// <summary>Slot starts as UTC <c>HH:mm</c>.</summary>
    private static string[] Times(IReadOnlyList<Slot> slots) =>
        [.. slots.Select(s => s.Start.UtcDateTime.ToString("HH:mm", CultureInfo.InvariantCulture))];

    private static Appointment Scheduled(DateTimeOffset start) =>
        Appointment.Schedule(new ClientBuilder().Build(), start, 60, null, DateOnly.FromDateTime(start.UtcDateTime), AppointmentParty.Trainer, null, _now).Value;
}
