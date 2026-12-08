using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Me.GetMyPackages;
using CoachDili.Application.Me.GetMyPayments;
using CoachDili.Application.Me.GetMyProfile;
using CoachDili.Application.Me.UpdateMyProfile;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

/// <summary>Client self-service, always scoped to the signed-in client (docs/auth.md §6).</summary>
internal sealed class MeEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me")
            .WithTags("Me")
            .RequireAuthorization(Policies.Client);

        group.MapGet("/profile", async Task<Results<Ok<MyProfileDto>, ProblemHttpResult>> (
                IQueryHandler<GetMyProfileQuery, MyProfileDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetMyProfileQuery(), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetMyProfile");

        group.MapPut("/profile", async Task<Results<NoContent, ProblemHttpResult>> (
                UpdateMyProfileRequest request,
                ICommandHandler<UpdateMyProfileCommand> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .WithName("UpdateMyProfile");

        group.MapGet("/packages", async Task<Results<Ok<IReadOnlyList<MyPackageDto>>, ProblemHttpResult>> (
                IQueryHandler<GetMyPackagesQuery, IReadOnlyList<MyPackageDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetMyPackagesQuery(), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetMyPackages");

        group.MapGet("/payments", async Task<Results<Ok<PagedList<MyPaymentDto>>, ProblemHttpResult>> (
                int? page,
                int? pageSize,
                IQueryHandler<GetMyPaymentsQuery, PagedList<MyPaymentDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetMyPaymentsQuery(page ?? 1, pageSize ?? Paging.DefaultPageSize), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetMyPayments");
    }
}

/// <param name="PreferredLanguage"><c>de</c> or <c>en</c>; also used for emails and the UI.</param>
public sealed record UpdateMyProfileRequest(string? Phone, string PreferredLanguage)
{
    public UpdateMyProfileCommand ToCommand() => new(Phone, PreferredLanguage);
}
