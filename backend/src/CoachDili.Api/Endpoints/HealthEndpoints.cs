using CoachDili.Api.Infrastructure;

namespace CoachDili.Api.Endpoints;

internal sealed class HealthEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/health", () => TypedResults.Ok(new HealthResponse("healthy")))
            .WithName("GetHealth")
            .WithTags("Health")
            .AllowAnonymous();
    }
}

public sealed record HealthResponse(string Status);
