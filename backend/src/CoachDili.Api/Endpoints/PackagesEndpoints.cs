using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Packages;
using CoachDili.Application.Packages.ActivatePackage;
using CoachDili.Application.Packages.CreatePackage;
using CoachDili.Application.Packages.DeactivatePackage;
using CoachDili.Application.Packages.GetPackageById;
using CoachDili.Application.Packages.GetPackages;
using CoachDili.Application.Packages.UpdatePackage;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Packages;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

/// <summary>Products (packages and single sessions) managed by the trainer (docs/domain.md §4.2).</summary>
internal sealed class PackagesEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trainer/packages")
            .WithTags("Packages")
            .RequireAuthorization(Policies.Trainer);

        group.MapGet("/", async Task<Results<Ok<IReadOnlyList<PackageDto>>, ProblemHttpResult>> (
                PackageStatusFilter? status,
                IQueryHandler<GetPackagesQuery, IReadOnlyList<PackageDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetPackagesQuery(status ?? PackageStatusFilter.All), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetPackages");

        group.MapPost("/", async Task<Results<Created<IdResponse>, ProblemHttpResult>> (
                CreatePackageRequest request,
                ICommandHandler<CreatePackageCommand, Guid> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/trainer/packages/{result.Value}", new IdResponse(result.Value))
                    : result.ToProblem();
            })
            .WithName("CreatePackage");

        group.MapGet("/{id:guid}", async Task<Results<Ok<PackageDto>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetPackageByIdQuery, PackageDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetPackageByIdQuery(id), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetPackageById");

        group.MapPut("/{id:guid}", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                UpdatePackageRequest request,
                ICommandHandler<UpdatePackageCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(request.ToCommand(id), cancellationToken)))
            .WithName("UpdatePackage");

        group.MapPost("/{id:guid}/activate", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<ActivatePackageCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new ActivatePackageCommand(id), cancellationToken)))
            .WithName("ActivatePackage");

        group.MapPost("/{id:guid}/deactivate", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<DeactivatePackageCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new DeactivatePackageCommand(id), cancellationToken)))
            .WithName("DeactivatePackage");
    }

    private static Results<NoContent, ProblemHttpResult> ToNoContent(Result result) =>
        result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
}

/// <param name="SessionCount">1 for <c>SingleSession</c>, 2–100 for <c>Package</c>.</param>
/// <param name="Price">Amount in the practice currency.</param>
/// <param name="ValidityDays">Null = never expires.</param>
public sealed record CreatePackageRequest(
    PackageKind Kind,
    string Name,
    string? Description,
    int SessionCount,
    int SessionDurationMinutes,
    decimal Price,
    int? ValidityDays,
    bool IsAvailableOnline,
    int SortOrder)
{
    public CreatePackageCommand ToCommand() =>
        new(Kind, Name, Description, SessionCount, SessionDurationMinutes, Price, ValidityDays, IsAvailableOnline, SortOrder);
}

/// <summary>Full update; the kind cannot be changed.</summary>
/// <param name="Price">Amount in the practice currency.</param>
/// <param name="ValidityDays">Null = never expires.</param>
public sealed record UpdatePackageRequest(
    string Name,
    string? Description,
    int SessionCount,
    int SessionDurationMinutes,
    decimal Price,
    int? ValidityDays,
    bool IsAvailableOnline,
    int SortOrder)
{
    public UpdatePackageCommand ToCommand(Guid packageId) =>
        new(packageId, Name, Description, SessionCount, SessionDurationMinutes, Price, ValidityDays, IsAvailableOnline, SortOrder);
}
