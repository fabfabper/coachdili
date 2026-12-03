namespace CoachDili.Api.Endpoints;

internal sealed class HealthEndpoints : IEndpointGroup
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/health", () => TypedResults.Ok(new HealthResponse("healthy")))
            .WithName("GetHealth")
            .WithTags("Health")
            .AllowAnonymous();
    }
}

public sealed record HealthResponse(string Status);
