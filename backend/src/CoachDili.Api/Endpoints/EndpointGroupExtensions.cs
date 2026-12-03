namespace CoachDili.Api.Endpoints;

public static class EndpointGroupExtensions
{
    public static IEndpointRouteBuilder MapEndpointGroups(this IEndpointRouteBuilder app)
    {
        var groups = typeof(IEndpointGroup).Assembly
            .GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && t.IsAssignableTo(typeof(IEndpointGroup)))
            .Select(t => (IEndpointGroup)ActivatorUtilities.CreateInstance(app.ServiceProvider, t));

        foreach (var group in groups)
        {
            group.MapEndpoints(app);
        }

        return app;
    }
}
