using CoachDili.Domain.Abstractions;
using Microsoft.AspNetCore.Antiforgery;

namespace CoachDili.Api.Infrastructure;

/// <summary>
/// Cookie-to-header CSRF protection (docs/auth.md §3): every mutating request under <c>/api</c> must send the
/// request token as <c>X-XSRF-TOKEN</c>. <c>/api/webhooks</c> is excluded (server-to-server, signature-verified).
/// </summary>
public static class AntiforgeryExtensions
{
    public const string HeaderName = "X-XSRF-TOKEN";
    public const string CookieName = "__Host-coachdili-antiforgery";

    /// <summary>Readable by the SPA, which echoes it in <see cref="HeaderName"/>. Not a secret on its own.</summary>
    public const string RequestTokenCookieName = "XSRF-TOKEN";

    public static IServiceCollection AddCoachDiliAntiforgery(this IServiceCollection services) =>
        services.AddAntiforgery(options =>
        {
            options.HeaderName = HeaderName;
            options.Cookie.Name = CookieName;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

    /// <summary>Adds the antiforgery filter to every <c>/api</c> endpoint (except webhooks) mapped through <paramref name="builder"/>.</summary>
    public static TBuilder RequireAntiforgeryForApi<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.Add(endpoint =>
        {
            if (endpoint is RouteEndpointBuilder { RoutePattern.RawText: { } pattern } && IsProtected(pattern))
            {
                endpoint.FilterFactories.Add((_, next) => context => ValidateAsync(context, next));
            }
        });

        return builder;
    }

    /// <summary>
    /// Issues a request token for the current <see cref="HttpContext.User"/> as the <see cref="RequestTokenCookieName"/>
    /// cookie. Must be re-issued whenever the user signs in or out, because tokens are bound to the identity.
    /// </summary>
    public static void IssueRequestTokenCookie(this HttpContext httpContext)
    {
        var tokens = httpContext.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(httpContext);
        httpContext.Response.Cookies.Append(RequestTokenCookieName, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
        });
    }

    private static bool IsProtected(string routePattern)
    {
        var path = "/" + routePattern.TrimStart('/');
        return (path.Equals("/api", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            && !path.StartsWith("/api/webhooks", StringComparison.OrdinalIgnoreCase);
    }

    private static async ValueTask<object?> ValidateAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        var method = httpContext.Request.Method;

        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method))
        {
            return await next(context);
        }

        var antiforgery = httpContext.RequestServices.GetRequiredService<IAntiforgery>();

        return await antiforgery.IsRequestValidAsync(httpContext)
            ? await next(context)
            : Result.Failure(ApiErrors.AntiforgeryTokenInvalid).ToProblem();
    }
}
