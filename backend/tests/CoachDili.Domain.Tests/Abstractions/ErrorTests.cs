using CoachDili.Domain.Abstractions;
using Shouldly;

namespace CoachDili.Domain.Tests.Abstractions;

public sealed class ErrorTests
{
    public static TheoryData<Func<string, string, Error>, ErrorType> Factories => new()
    {
        { Error.Failure, ErrorType.Failure },
        { Error.Validation, ErrorType.Validation },
        { Error.NotFound, ErrorType.NotFound },
        { Error.Conflict, ErrorType.Conflict },
        { Error.Problem, ErrorType.Problem },
        { Error.Forbidden, ErrorType.Forbidden },
        { Error.Unavailable, ErrorType.Unavailable },
        { Error.Unauthorized, ErrorType.Unauthorized },
        { Error.Locked, ErrorType.Locked },
    };

    [Theory]
    [MemberData(nameof(Factories))]
    public void Factory_CreatesErrorWithMatchingType(Func<string, string, Error> factory, ErrorType expectedType)
    {
        var error = factory("Noun.Reason", "Description.");

        error.ShouldBe(new Error("Noun.Reason", "Description.", expectedType));
    }
}
