using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Scheduling;
using Shouldly;

namespace CoachDili.Domain.Tests.Scheduling;

public sealed class WeeklyAvailabilityTests
{
    private static readonly TimeOnly _eight = new(8, 0);
    private static readonly TimeOnly _noon = new(12, 0);

    [Fact]
    public void CreateEmpty_HasNoRules()
    {
        var availability = WeeklyAvailability.CreateEmpty();

        availability.Id.ShouldBe(WeeklyAvailabilityId.Singleton);
        availability.Rules.ShouldBeEmpty();
    }

    [Fact]
    public void Replace_ValidRules_StoresThemSortedMondayFirstThenByStart()
    {
        var availability = WeeklyAvailability.CreateEmpty();

        var result = availability.Replace(
        [
            (DayOfWeek.Sunday, new TimeOnly(9, 0), _noon),
            (DayOfWeek.Monday, new TimeOnly(14, 0), new TimeOnly(18, 0)),
            (DayOfWeek.Monday, _eight, _noon),
        ]);

        result.IsSuccess.ShouldBeTrue();
        availability.Rules.Select(r => (r.DayOfWeek, r.StartTime, r.EndTime)).ShouldBe(
        [
            (DayOfWeek.Monday, _eight, _noon),
            (DayOfWeek.Monday, new TimeOnly(14, 0), new TimeOnly(18, 0)),
            (DayOfWeek.Sunday, new TimeOnly(9, 0), _noon),
        ]);
    }

    [Fact]
    public void Replace_EmptyList_RemovesAllRules()
    {
        var availability = WeeklyAvailability.CreateEmpty();
        availability.Replace([(DayOfWeek.Monday, _eight, _noon)]);

        availability.Replace([]).IsSuccess.ShouldBeTrue();

        availability.Rules.ShouldBeEmpty();
    }

    [Fact]
    public void Replace_AdjacentWindowsOnTheSameDay_AreAllowed()
    {
        var availability = WeeklyAvailability.CreateEmpty();

        var result = availability.Replace([(DayOfWeek.Monday, _eight, _noon), (DayOfWeek.Monday, _noon, new TimeOnly(13, 0))]);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Replace_SameWindowOnDifferentDays_IsAllowed()
    {
        var availability = WeeklyAvailability.CreateEmpty();

        var result = availability.Replace([(DayOfWeek.Monday, _eight, _noon), (DayOfWeek.Tuesday, _eight, _noon)]);

        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(8, 12)]
    [InlineData(11, 13)]
    [InlineData(7, 9)]
    [InlineData(9, 10)]
    [InlineData(7, 13)]
    public void Replace_OverlappingWindowsOnTheSameDay_FailsOnTheLaterRule(int startHour, int endHour)
    {
        var availability = WeeklyAvailability.CreateEmpty();

        var result = availability.Replace(
        [
            (DayOfWeek.Monday, _eight, _noon),
            (DayOfWeek.Monday, new TimeOnly(startHour, 0), new TimeOnly(endHour, 0)),
        ]);

        Flatten(result).ShouldBe([$"rules[1].startTime:{AvailabilityErrors.Overlap}"]);
        availability.Rules.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(12, 12)]
    [InlineData(12, 8)]
    public void Replace_EndNotAfterStart_Fails(int startHour, int endHour)
    {
        var result = WeeklyAvailability.CreateEmpty().Replace(
            [(DayOfWeek.Monday, new TimeOnly(startHour, 0), new TimeOnly(endHour, 0))]);

        Errors(result)["rules[0].endTime"].ShouldBe([AvailabilityErrors.EndNotAfterStart]);
    }

    [Fact]
    public void Replace_UndefinedDayOrSecondsInTimes_FailsPerField()
    {
        var result = WeeklyAvailability.CreateEmpty().Replace(
        [
            (DayOfWeek.Monday, _eight, _noon),
            ((DayOfWeek)7, new TimeOnly(8, 0, 30), new TimeOnly(9, 0, 0, 1)),
        ]);

        Flatten(result).ShouldBe(
        [
            $"rules[1].dayOfWeek:{AvailabilityErrors.DayOfWeekInvalid}",
            $"rules[1].endTime:{AvailabilityErrors.TimeInvalid}",
            $"rules[1].startTime:{AvailabilityErrors.TimeInvalid}",
        ]);
    }

    [Fact]
    public void Replace_MoreThanMaxRules_Fails()
    {
        var rules = Enumerable.Range(0, WeeklyAvailability.MaxRules + 1)
            .Select(i => (DayOfWeek.Monday, new TimeOnly(0, 0).AddMinutes(i * 20), new TimeOnly(0, 0).AddMinutes((i * 20) + 10)))
            .ToList();

        var result = WeeklyAvailability.CreateEmpty().Replace(rules);

        Errors(result)["rules"].ShouldBe([AvailabilityErrors.TooManyRules]);
    }

    [Fact]
    public void Replace_Invalid_KeepsThePreviousRules()
    {
        var availability = WeeklyAvailability.CreateEmpty();
        availability.Replace([(DayOfWeek.Monday, _eight, _noon)]);

        availability.Replace([(DayOfWeek.Friday, _noon, _eight)]).IsFailure.ShouldBeTrue();

        availability.Rules.Single().DayOfWeek.ShouldBe(DayOfWeek.Monday);
    }

    private static IReadOnlyDictionary<string, string[]> Errors(Result result) =>
        result.Error.ShouldBeOfType<ValidationError>().Errors;

    private static string[] Flatten(Result result) =>
        [.. Errors(result).SelectMany(e => e.Value.Select(code => $"{e.Key}:{code}")).Order(StringComparer.Ordinal)];
}
