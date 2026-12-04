using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Domain.Abstractions;
using CoachDili.Infrastructure.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;

namespace CoachDili.Api.IntegrationTests.TestUtilities;

public sealed record EchoRequest(ErrorType Type);

public sealed record AntiforgeryTokenResponse(string Token);

public sealed record CurrentUserResponse(Guid? UserId, bool IsTrainer, Guid? ClientId);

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

        // Signs in without a password until the real login endpoint exists (M1-2).
        test.MapPost("/sign-in/{userId:guid}", async Task<IResult> (
            Guid userId,
            UserManager<ApplicationUser> users,
            SignInManager<ApplicationUser> signInManager) =>
        {
            var user = await users.FindByIdAsync(userId.ToString());
            if (user is null)
            {
                return TypedResults.NotFound();
            }

            await signInManager.SignInAsync(user, isPersistent: false);
            return TypedResults.NoContent();
        });

        var api = app.MapGroup("/api/test");

        api.MapGet("/antiforgery-token", (HttpContext context, IAntiforgery antiforgery) =>
                TypedResults.Ok(new AntiforgeryTokenResponse(antiforgery.GetAndStoreTokens(context).RequestToken!)))
            .AllowAnonymous();

        api.MapPost("/echo", (EchoRequest request) => TypedResults.Ok(request)).AllowAnonymous();

        api.MapGet("/rate-limited", () => TypedResults.Ok()).AllowAnonymous().RequireRateLimiting(RateLimitPolicies.Auth);

        // Deliberately without any authorization metadata: the fallback policy must apply.
        api.MapGet("/protected", () => TypedResults.Ok());

        api.MapGet("/trainer-only", () => TypedResults.Ok()).RequireAuthorization(Policies.Trainer);
        api.MapGet("/client-only", () => TypedResults.Ok()).RequireAuthorization(Policies.Client);
        api.MapGet("/current-user", (ICurrentUser user) =>
                TypedResults.Ok(new CurrentUserResponse(user.UserId, user.IsTrainer, user.ClientId)))
            .RequireAuthorization(Policies.Authenticated);

        app.MapPost("/api/webhooks/test", () => TypedResults.Ok()).AllowAnonymous();
    }
}
