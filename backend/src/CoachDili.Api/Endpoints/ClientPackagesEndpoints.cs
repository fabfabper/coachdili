using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.ClientPackages;
using CoachDili.Application.ClientPackages.CancelClientPackage;
using CoachDili.Application.ClientPackages.ExtendClientPackage;
using CoachDili.Application.ClientPackages.GetClientPackageById;
using CoachDili.Application.ClientPackages.GetClientPackages;
using CoachDili.Application.ClientPackages.SellPackage;
using CoachDili.Domain.Abstractions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

/// <summary>Products sold to clients: trainer sale, extend, cancel (docs/domain.md §4.3).</summary>
internal sealed class ClientPackagesEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trainer")
            .WithTags("ClientPackages")
            .RequireAuthorization(Policies.Trainer);

        group.MapGet("/clients/{clientId:guid}/packages", async Task<Results<Ok<IReadOnlyList<ClientPackageDto>>, ProblemHttpResult>> (
                Guid clientId,
                IQueryHandler<GetClientPackagesQuery, IReadOnlyList<ClientPackageDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetClientPackagesQuery(clientId), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetClientPackages");

        group.MapPost("/clients/{clientId:guid}/packages", async Task<Results<Created<IdResponse>, ProblemHttpResult>> (
                Guid clientId,
                SellPackageRequest request,
                ICommandHandler<SellPackageCommand, Guid> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(clientId), cancellationToken);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/trainer/client-packages/{result.Value}", new IdResponse(result.Value))
                    : result.ToProblem();
            })
            .WithName("SellPackage");

        group.MapGet("/client-packages/{id:guid}", async Task<Results<Ok<ClientPackageDto>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetClientPackageByIdQuery, ClientPackageDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetClientPackageByIdQuery(id), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetClientPackageById");

        group.MapPost("/client-packages/{id:guid}/extend", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                ExtendClientPackageRequest request,
                ICommandHandler<ExtendClientPackageCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new ExtendClientPackageCommand(id, request.ValidUntil, request.Version), cancellationToken)))
            .WithName("ExtendClientPackage");

        group.MapPost("/client-packages/{id:guid}/cancel", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                CancelClientPackageRequest request,
                ICommandHandler<CancelClientPackageCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new CancelClientPackageCommand(id, request.Version), cancellationToken)))
            .WithName("CancelClientPackage");
    }

    private static Results<NoContent, ProblemHttpResult> ToNoContent(Result result) =>
        result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
}

/// <param name="Price">Override of the product price (discount, 0 allowed); omitted = the product price.</param>
/// <param name="ValidFrom">Start of validity (practice time zone); omitted = today.</param>
public sealed record SellPackageRequest(Guid PackageId, decimal? Price, DateOnly? ValidFrom)
{
    public SellPackageCommand ToCommand(Guid clientId) => new(clientId, PackageId, Price, ValidFrom);
}

/// <param name="ValidUntil">New last valid day; must be later than the current one.</param>
public sealed record ExtendClientPackageRequest(DateOnly ValidUntil, uint Version);

public sealed record CancelClientPackageRequest(uint Version);
