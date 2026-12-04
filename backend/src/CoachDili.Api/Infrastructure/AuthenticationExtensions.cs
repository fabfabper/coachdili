using CoachDili.Application.Abstractions.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace CoachDili.Api.Infrastructure;

/// <summary>Cookie authentication (docs/auth.md §2) and authorization policies (§6). Identity itself is registered by Infrastructure.</summary>
public static class AuthenticationExtensions
{
    public const string CookieName = "__Host-coachdili";

    public static IServiceCollection AddCoachDiliAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = CookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.SlidingExpiration = true;

            // The API answers with status codes; it never redirects to a login page.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        // Endpoints without an explicit policy or .AllowAnonymous() require a signed-in user (fail closed).
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.Trainer, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Trainer))
            .AddPolicy(Policies.Client, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Client))
            .AddPolicy(Policies.Authenticated, policy => policy.RequireAuthenticatedUser());

        return services;
    }
}
