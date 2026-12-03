namespace CoachDili.Api.Infrastructure;

public static class EndpointGroupExtensions
{
    public static IServiceCollection AddEndpointGroups(this IServiceCollection services)
    {
        var endpointGroupTypes = typeof(IEndpointGroup).Assembly
            .GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && t.IsAssignableTo(typeof(IEndpointGroup)));

        foreach (var type in endpointGroupTypes)
        {
            services.AddSingleton(typeof(IEndpointGroup), type);
        }

        return services;
    }

    public static IEndpointRouteBuilder MapEndpointGroups(this IEndpointRouteBuilder app)
    {
        var root = app.MapGroup(string.Empty).RequireAntiforgeryForApi();

        foreach (var group in app.ServiceProvider.GetServices<IEndpointGroup>())
        {
            group.Map(root);
        }

        return app;
    }
}
