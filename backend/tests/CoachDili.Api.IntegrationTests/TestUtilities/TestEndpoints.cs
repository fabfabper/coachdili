using CoachDili.Api.Infrastructure;
using CoachDili.Domain.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoachDili.Api.IntegrationTests.TestUtilities;

/// <summary>Test-only endpoints that exercise the error-handling pipeline.</summary>
internal sealed class TestEndpoints : IEndpointGroup
{
    public const string ExceptionMessage = "Sensitive internal detail";

    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/test").AllowAnonymous();

        group.MapGet("/errors/{type}", (ErrorType type) =>
            Result.Failure(new Error("Test.Reason", "Test description.", type)).ToProblem());

        group.MapGet("/validation", () =>
            Result.Failure(new ValidationError(new Dictionary<string, string[]>
            {
                ["firstName"] = ["Clients.FirstNameRequired"],
            })).ToProblem());

        group.MapGet("/throw", IResult () => throw new InvalidOperationException(ExceptionMessage));
    }
}
