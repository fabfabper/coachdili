using CoachDili.Api.Infrastructure;
using CoachDili.Domain.Abstractions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoachDili.Api.IntegrationTests.TestUtilities;

public sealed record EchoRequest(ErrorType Type);

public sealed record AntiforgeryTokenResponse(string Token);

/// <summary>Test-only endpoints that exercise the HTTP pipeline conventions.</summary>
internal sealed class TestEndpoints : IEndpointGroup
{
    public const string ExceptionMessage = "Sensitive internal detail";

    public void Map(IEndpointRouteBuilder app)
    {
        var test = app.MapGroup("/test").AllowAnonymous();

        test.MapGet("/errors/{type}", (ErrorType type) =>
            Result.Failure(new Error("Test.Reason", "Test description.", type)).ToProblem());

        test.MapGet("/validation", () =>
            Result.Failure(new ValidationError(new Dictionary<string, string[]>
            {
                ["firstName"] = ["Clients.FirstNameRequired"],
            })).ToProblem());

        test.MapGet("/throw", IResult () => throw new InvalidOperationException(ExceptionMessage));

        var api = app.MapGroup("/api/test");

        api.MapGet("/antiforgery-token", (HttpContext context, IAntiforgery antiforgery) =>
                TypedResults.Ok(new AntiforgeryTokenResponse(antiforgery.GetAndStoreTokens(context).RequestToken!)))
            .AllowAnonymous();

        api.MapPost("/echo", (EchoRequest request) => TypedResults.Ok(request)).AllowAnonymous();

        api.MapGet("/rate-limited", () => TypedResults.Ok()).AllowAnonymous().RequireRateLimiting(RateLimitPolicies.Auth);

        // Deliberately without any authorization metadata: the fallback policy must apply.
        api.MapGet("/protected", () => TypedResults.Ok());

        app.MapPost("/api/webhooks/test", () => TypedResults.Ok()).AllowAnonymous();
    }
}
