using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Clients.ArchiveClient;
using CoachDili.Application.Clients.CreateClient;
using CoachDili.Application.Clients.GetClientById;
using CoachDili.Application.Clients.GetClients;
using CoachDili.Application.Clients.InviteClient;
using CoachDili.Application.Clients.ReactivateClient;
using CoachDili.Application.Clients.UpdateClient;
using CoachDili.Domain.Abstractions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

internal sealed class ClientsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trainer/clients")
            .WithTags("Clients")
            .RequireAuthorization(Policies.Trainer);

        group.MapGet("/", async Task<Results<Ok<PagedList<ClientListItemDto>>, ProblemHttpResult>> (
                string? search,
                ClientStatusFilter? status,
                string? sort,
                int? page,
                int? pageSize,
                IQueryHandler<GetClientsQuery, PagedList<ClientListItemDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var query = new GetClientsQuery(
                    search,
                    status ?? ClientStatusFilter.Active,
                    sort,
                    page ?? 1,
                    pageSize ?? Paging.DefaultPageSize);
                var result = await handler.Handle(query, cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetClients");

        group.MapPost("/", async Task<Results<Created<IdResponse>, ProblemHttpResult>> (
                CreateClientRequest request,
                ICommandHandler<CreateClientCommand, Guid> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/trainer/clients/{result.Value}", new IdResponse(result.Value))
                    : result.ToProblem();
            })
            .WithName("CreateClient");

        group.MapGet("/{id:guid}", async Task<Results<Ok<ClientDetailsDto>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetClientByIdQuery, ClientDetailsDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetClientByIdQuery(id), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetClientById");

        group.MapPut("/{id:guid}", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                UpdateClientRequest request,
                ICommandHandler<UpdateClientCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(request.ToCommand(id), cancellationToken)))
            .WithName("UpdateClient");

        group.MapPost("/{id:guid}/archive", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<ArchiveClientCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new ArchiveClientCommand(id), cancellationToken)))
            .WithName("ArchiveClient");

        group.MapPost("/{id:guid}/reactivate", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<ReactivateClientCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new ReactivateClientCommand(id), cancellationToken)))
            .WithName("ReactivateClient");

        group.MapPost("/{id:guid}/invite", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<InviteClientCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new InviteClientCommand(id), cancellationToken)))
            .WithName("InviteClient");
    }

    private static Results<NoContent, ProblemHttpResult> ToNoContent(Result result) =>
        result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
}

/// <param name="PreferredLanguage"><c>de</c>/<c>en</c>; omitted = the practice default language.</param>
public sealed record CreateClientRequest(
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    DateOnly? DateOfBirth,
    string? PreferredLanguage,
    string? TrainerNotes)
{
    public CreateClientCommand ToCommand() =>
        new(FirstName, LastName, Email, Phone, DateOfBirth, PreferredLanguage, TrainerNotes);
}

/// <param name="PreferredLanguage"><c>de</c> or <c>en</c>.</param>
public sealed record UpdateClientRequest(
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    DateOnly? DateOfBirth,
    string PreferredLanguage,
    string? TrainerNotes)
{
    public UpdateClientCommand ToCommand(Guid clientId) =>
        new(clientId, FirstName, LastName, Email, Phone, DateOfBirth, PreferredLanguage, TrainerNotes);
}
