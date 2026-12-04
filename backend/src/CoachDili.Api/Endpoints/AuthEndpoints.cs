using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Auth.GetCurrentUser;
using CoachDili.Application.Auth.Login;
using CoachDili.Application.Auth.Logout;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

internal sealed class AuthEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapGet("/antiforgery", (HttpContext httpContext) =>
            {
                httpContext.IssueRequestTokenCookie();
                return TypedResults.NoContent();
            })
            .WithName("GetAntiforgeryToken")
            .AllowAnonymous();

        group.MapPost("/login", async Task<Results<NoContent, ProblemHttpResult>> (
                LoginRequest request,
                ICommandHandler<LoginCommand> handler,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                if (result.IsFailure)
                {
                    return result.ToProblem();
                }

                httpContext.IssueRequestTokenCookie();
                return TypedResults.NoContent();
            })
            .WithName("Login")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth);

        group.MapPost("/logout", async Task<Results<NoContent, ProblemHttpResult>> (
                ICommandHandler<LogoutCommand> handler,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new LogoutCommand(), cancellationToken);
                if (result.IsFailure)
                {
                    return result.ToProblem();
                }

                httpContext.IssueRequestTokenCookie();
                return TypedResults.NoContent();
            })
            .WithName("Logout")
            .RequireAuthorization(Policies.Authenticated);

        group.MapGet("/me", async Task<Results<Ok<CurrentUserDto>, ProblemHttpResult>> (
                IQueryHandler<GetCurrentUserQuery, CurrentUserDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetCurrentUserQuery(), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetCurrentUser")
            .RequireAuthorization(Policies.Authenticated);
    }
}

public sealed record LoginRequest(string Email, string Password, bool RememberMe)
{
    public LoginCommand ToCommand() => new(Email, Password, RememberMe);
}
