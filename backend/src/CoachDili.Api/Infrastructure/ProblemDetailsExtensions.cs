using System.Diagnostics;

namespace CoachDili.Api.Infrastructure;

public static class ProblemDetailsExtensions
{
    public const string Code = "code";
    public const string TraceId = "traceId";

    /// <summary>Every problem response (including 401/404 from status code pages) gets a <c>traceId</c>.</summary>
    public static IServiceCollection AddCoachDiliProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
            context.ProblemDetails.Extensions.TryAdd(
                TraceId,
                Activity.Current?.Id ?? context.HttpContext.TraceIdentifier));

        return services.AddExceptionHandler<GlobalExceptionHandler>();
    }
}
