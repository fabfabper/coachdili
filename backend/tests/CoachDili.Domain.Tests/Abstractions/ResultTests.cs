using CoachDili.Domain.Abstractions;
using Shouldly;

namespace CoachDili.Domain.Tests.Abstractions;

public sealed class ResultTests
{
    private static readonly Error _error = Error.Conflict("Test.Conflict", "Conflict.");

    [Fact]
    public void Success_WithoutValue_IsSuccessWithNoError()
    {
        var result = Result.Success();

        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.Error.ShouldBe(Error.None);
    }

    [Fact]
    public void Failure_WithError_IsFailureCarryingTheError()
    {
        var result = Result.Failure(_error);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(_error);
    }

    [Fact]
    public void Failure_WithErrorNone_Throws()
    {
        Should.Throw<ArgumentException>(() => Result.Failure(Error.None));
    }

    [Fact]
    public void Value_OnSuccess_ReturnsValue()
    {
        Result<int> result = 42;

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
    }

    [Fact]
    public void Value_OnFailure_Throws()
    {
        Result<int> result = _error;

        result.IsFailure.ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => result.Value).Message.ShouldContain("Test.Conflict");
    }

    [Fact]
    public void ImplicitConversion_FromError_CreatesFailedResult()
    {
        Result result = _error;

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(_error);
    }
}
