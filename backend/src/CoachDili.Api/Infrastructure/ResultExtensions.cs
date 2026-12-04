using CoachDili.Domain.Abstractions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace CoachDili.Api.Infrastructure;

public static class ResultExtensions
{
    /// <summary>Maps a failed result to RFC 9457 ProblemDetails with the error code as extension <c>code</c>.</summary>
    public static ProblemHttpResult ToProblem(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsSuccess)
        {
            throw new InvalidOperationException("A successful result cannot be converted to a problem.");
        }

        var error = result.Error;

        var problem = error is ValidationError validationError
            ? new HttpValidationProblemDetails(new Dictionary<string, string[]>(validationError.Errors))
            : new ProblemDetails();

        problem.Status = ToStatusCode(error.Type);
        problem.Detail = error.Description;
        problem.Extensions[ProblemDetailsExtensions.Code] = error.Code;

        return TypedResults.Problem(problem);
    }

    private static int ToStatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Locked => StatusCodes.Status423Locked,
        ErrorType.Problem => StatusCodes.Status422UnprocessableEntity,
        ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}
