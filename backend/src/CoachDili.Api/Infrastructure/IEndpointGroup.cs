namespace CoachDili.Api.Infrastructure;

/// <summary>One implementation per feature; discovered by <see cref="EndpointGroupExtensions.AddEndpointGroups"/>.</summary>
public interface IEndpointGroup
{
    void Map(IEndpointRouteBuilder app);
}
