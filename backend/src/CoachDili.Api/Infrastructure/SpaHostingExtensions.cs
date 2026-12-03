using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace CoachDili.Api.Infrastructure;

/// <summary>
/// Production hosting of the built SPA from <c>wwwroot</c> (same origin as the API). In development Vite serves the SPA.
/// </summary>
public static class SpaHostingExtensions
{
    private const string _indexFile = "index.html";

    private static readonly StaticFileOptions _staticFileOptions = new() { OnPrepareResponse = SetCacheHeaders };

    public static IApplicationBuilder UseSpaAssets(this IApplicationBuilder app) => app.UseStaticFiles(_staticFileOptions);

    public static IEndpointRouteBuilder MapSpaFallback(this IEndpointRouteBuilder app)
    {
        // Unknown API routes must stay 404 problems and never return the SPA's index.html.
        app.MapFallback("/api/{**path}", () => TypedResults.NotFound()).AllowAnonymous();

        app.MapFallbackToFile(_indexFile, _staticFileOptions).AllowAnonymous();

        // Missing files (paths with an extension) are a plain 404. Without this endpoint the authorization
        // fallback policy would answer 401 for unmatched requests.
        app.MapFallback("{*path:file}", () => TypedResults.NotFound()).AllowAnonymous();

        return app;
    }

    private static void SetCacheHeaders(StaticFileResponseContext context)
    {
        var headers = context.Context.Response.Headers;

        if (context.File.Name == _indexFile)
        {
            headers.CacheControl = "no-cache";
        }
        else if (context.Context.Request.Path.StartsWithSegments("/assets", StringComparison.OrdinalIgnoreCase))
        {
            // Vite fingerprints everything under /assets, so these files never change.
            headers.CacheControl = "public, max-age=31536000, immutable";
        }
    }
}
