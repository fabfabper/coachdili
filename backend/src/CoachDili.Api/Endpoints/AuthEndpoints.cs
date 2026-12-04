using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Auth.AcceptInvitation;
using CoachDili.Application.Auth.ChangePassword;
using CoachDili.Application.Auth.ForgotPassword;
using CoachDili.Application.Auth.GetCurrentUser;
using CoachDili.Application.Auth.Login;
using CoachDili.Application.Auth.Logout;
using CoachDili.Application.Auth.ResetPassword;
using CoachDili.Domain.Common;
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

        group.MapPost("/invitations/accept", async Task<Results<NoContent, ProblemHttpResult>> (
                AcceptInvitationRequest request,
                ICommandHandler<AcceptInvitationCommand> handler,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                if (result.IsFailure)
                {
                    return result.ToProblem();
                }

                // Signed in now: the antiforgery token must be bound to the new identity.
                httpContext.IssueRequestTokenCookie();
                return TypedResults.NoContent();
            })
            .WithName("AcceptInvitation")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth);

        var password = group.MapGroup("/password");

        password.MapPost("/forgot", async Task<Results<Accepted, ProblemHttpResult>> (
                ForgotPasswordRequest request,
                ICommandHandler<ForgotPasswordCommand> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                return result.IsSuccess ? TypedResults.Accepted((string?)null) : result.ToProblem();
            })
            .WithName("ForgotPassword")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth);

        password.MapPost("/reset", async Task<Results<NoContent, ProblemHttpResult>> (
                ResetPasswordRequest request,
                ICommandHandler<ResetPasswordCommand> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .WithName("ResetPassword")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth);

        password.MapPost("/change", async Task<Results<NoContent, ProblemHttpResult>> (
                ChangePasswordRequest request,
                ICommandHandler<ChangePasswordCommand> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .WithName("ChangePassword")
            .RequireAuthorization(Policies.Authenticated);
    }
}

public sealed record LoginRequest(string Email, string Password, bool RememberMe)
{
    public LoginCommand ToCommand() => new(Email, Password, RememberMe);
}

/// <param name="Language">UI language of the requester (<c>de</c>/<c>en</c>) for the email; optional.</param>
public sealed record ForgotPasswordRequest(string Email, string? Language)
{
    public ForgotPasswordCommand ToCommand() => new(Email, LanguageCodes.FromCode(Language));
}

/// <param name="Token">The token from the reset link, unchanged.</param>
public sealed record ResetPasswordRequest(string Email, string Token, string NewPassword)
{
    public ResetPasswordCommand ToCommand() => new(Email, Token, NewPassword);
}

/// <param name="Token">The token from the invitation link, unchanged.</param>
public sealed record AcceptInvitationRequest(Guid UserId, string Token, string Password)
{
    public AcceptInvitationCommand ToCommand() => new(UserId, Token, Password);
}

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword)
{
    public ChangePasswordCommand ToCommand() => new(CurrentPassword, NewPassword);
}
