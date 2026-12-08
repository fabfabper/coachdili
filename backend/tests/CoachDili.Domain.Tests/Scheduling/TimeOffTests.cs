using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Scheduling;
using Shouldly;

namespace CoachDili.Domain.Tests.Scheduling;

public sealed class TimeOffTests
{
    private static readonly DateTimeOffset _start = new(2027, 7, 1, 8, 0, 0, TimeSpan.FromHours(2));

    [Fact]
    public void Create_Valid_StoresUtcTimesAndTrimmedReason()
    {
        var timeOff = TimeOff.Create(_start, _start.AddDays(14), "  Holidays ").Value;

        timeOff.Id.Value.ShouldNotBe(Guid.Empty);
        timeOff.Start.ShouldBe(_start);
        timeOff.Start.Offset.ShouldBe(TimeSpan.Zero);
        timeOff.End.ShouldBe(_start.AddDays(14));
        timeOff.End.Offset.ShouldBe(TimeSpan.Zero);
        timeOff.Reason.ShouldBe("Holidays");
    }

    [Fact]
    public void Create_BlankReason_StoresNull()
    {
        TimeOff.Create(_start, _start.AddHours(1), "  ").Value.Reason.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_EndNotAfterStart_Fails(int hours)
    {
        var result = TimeOff.Create(_start, _start.AddHours(hours), null);

        Errors(result)["end"].ShouldBe([TimeOffErrors.EndNotAfterStart]);
    }

    [Fact]
    public void Create_ReasonTooLong_Fails()
    {
        var result = TimeOff.Create(_start, _start.AddHours(1), new string('x', TimeOff.ReasonMaxLength + 1));

        Errors(result)["reason"].ShouldBe([TimeOffErrors.ReasonTooLong]);
    }

    [Fact]
    public void Update_Invalid_KeepsThePreviousValues()
    {
        var timeOff = TimeOff.Create(_start, _start.AddHours(1), "Doctor").Value;

        timeOff.Update(_start, _start, null).IsFailure.ShouldBeTrue();

        (timeOff.End, timeOff.Reason).ShouldBe((_start.AddHours(1), "Doctor"));
    }

    [Fact]
    public void Update_Valid_ReplacesAllValues()
    {
        var timeOff = TimeOff.Create(_start, _start.AddHours(1), "Doctor").Value;

        timeOff.Update(_start.AddDays(1), _start.AddDays(2), null).IsSuccess.ShouldBeTrue();

        (timeOff.Start, timeOff.End, timeOff.Reason).ShouldBe((_start.AddDays(1), _start.AddDays(2), (string?)null));
    }

    [Theory]
    [InlineData(-2, -1, false)]
    [InlineData(-1, 0, false)]
    [InlineData(-1, 1, true)]
    [InlineData(1, 2, true)]
    [InlineData(3, 4, false)]
    [InlineData(-1, 4, true)]
    public void Overlaps_HalfOpenIntervals(int startHours, int endHours, bool expected)
    {
        var timeOff = TimeOff.Create(_start, _start.AddHours(3), null).Value;

        timeOff.Overlaps(_start.AddHours(startHours), _start.AddHours(endHours)).ShouldBe(expected);
    }

    private static IReadOnlyDictionary<string, string[]> Errors(Result result) =>
        result.Error.ShouldBeOfType<ValidationError>().Errors;
}
