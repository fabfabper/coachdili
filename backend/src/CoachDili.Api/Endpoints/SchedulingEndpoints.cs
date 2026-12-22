using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Scheduling;
using CoachDili.Application.Scheduling.CreateTimeOff;
using CoachDili.Application.Scheduling.DeleteTimeOff;
using CoachDili.Application.Scheduling.GetAvailability;
using CoachDili.Application.Scheduling.GetAvailabilityWindows;
using CoachDili.Application.Scheduling.GetMySlots;
using CoachDili.Application.Scheduling.GetSlots;
using CoachDili.Application.Scheduling.GetTimeOffs;
using CoachDili.Application.Scheduling.UpdateAvailability;
using CoachDili.Application.Scheduling.UpdateTimeOff;
using CoachDili.Domain.Abstractions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

/// <summary>Weekly availability, time off and bookable slots (docs/domain.md §4.7, §5).</summary>
internal sealed class SchedulingEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var availability = app.MapGroup("/api/trainer/availability")
            .WithTags("Scheduling")
            .RequireAuthorization(Policies.Trainer);

        availability.MapGet("/", async Task<Results<Ok<AvailabilityDto>, ProblemHttpResult>> (
                IQueryHandler<GetAvailabilityQuery, AvailabilityDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetAvailabilityQuery(), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetAvailability");

        // Returns the saved rules with their new version, so the editor can keep saving.
        availability.MapPut("/", async Task<Results<Ok<AvailabilityDto>, ProblemHttpResult>> (
                UpdateAvailabilityRequest request,
                ICommandHandler<UpdateAvailabilityCommand> handler,
                IQueryHandler<GetAvailabilityQuery, AvailabilityDto> query,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                if (result.IsFailure)
                {
                    return result.ToProblem();
                }

                var saved = await query.Handle(new GetAvailabilityQuery(), cancellationToken);
                return saved.IsSuccess ? TypedResults.Ok(saved.Value) : saved.ToProblem();
            })
            .WithName("UpdateAvailability");

        // Concrete windows (weekly availability − time off) for the trainer calendar.
        availability.MapGet("/windows", async Task<Results<Ok<IReadOnlyList<AvailabilityWindowDto>>, ProblemHttpResult>> (
                DateOnly? from,
                DateOnly? to,
                IQueryHandler<GetAvailabilityWindowsQuery, IReadOnlyList<AvailabilityWindowDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetAvailabilityWindowsQuery(from, to), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetAvailabilityWindows");

        var timeOff = app.MapGroup("/api/trainer/time-off")
            .WithTags("Scheduling")
            .RequireAuthorization(Policies.Trainer);

        timeOff.MapGet("/", async Task<Results<Ok<PagedList<TimeOffDto>>, ProblemHttpResult>> (
                bool? includePast,
                int? page,
                int? pageSize,
                IQueryHandler<GetTimeOffsQuery, PagedList<TimeOffDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var query = new GetTimeOffsQuery(includePast ?? false, page ?? 1, pageSize ?? Paging.DefaultPageSize);
                var result = await handler.Handle(query, cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetTimeOffs");

        timeOff.MapPost("/", async Task<Results<Created<IdResponse>, ProblemHttpResult>> (
                TimeOffRequest request,
                ICommandHandler<CreateTimeOffCommand, Guid> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new CreateTimeOffCommand(request.Start, request.End, request.Reason), cancellationToken);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/trainer/time-off/{result.Value}", new IdResponse(result.Value))
                    : result.ToProblem();
            })
            .WithName("CreateTimeOff");

        timeOff.MapPut("/{id:guid}", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                TimeOffRequest request,
                ICommandHandler<UpdateTimeOffCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new UpdateTimeOffCommand(id, request.Start, request.End, request.Reason), cancellationToken)))
            .WithName("UpdateTimeOff");

        timeOff.MapDelete("/{id:guid}", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<DeleteTimeOffCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new DeleteTimeOffCommand(id), cancellationToken)))
            .WithName("DeleteTimeOff");

        app.MapGet("/api/trainer/slots", async Task<Results<Ok<IReadOnlyList<SlotDto>>, ProblemHttpResult>> (
                DateOnly? from,
                DateOnly? to,
                int? durationMinutes,
                IQueryHandler<GetSlotsQuery, IReadOnlyList<SlotDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetSlotsQuery(from, to, durationMinutes ?? 0), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetSlots")
            .WithTags("Scheduling")
            .RequireAuthorization(Policies.Trainer);

        app.MapGet("/api/me/slots", async Task<Results<Ok<IReadOnlyList<SlotDto>>, ProblemHttpResult>> (
                DateOnly? from,
                DateOnly? to,
                Guid? clientPackageId,
                Guid? packageId,
                IQueryHandler<GetMySlotsQuery, IReadOnlyList<SlotDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetMySlotsQuery(from, to, clientPackageId, packageId), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetMySlots")
            .WithTags("Scheduling")
            .RequireAuthorization(Policies.Client);
    }

    private static Results<NoContent, ProblemHttpResult> ToNoContent(Result result) =>
        result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
}

/// <param name="Version">The <c>version</c> from <c>GET /api/trainer/availability</c>.</param>
/// <param name="Rules">All rules (full replacement); times as <c>HH:mm</c> in the practice time zone.</param>
public sealed record UpdateAvailabilityRequest(uint Version, IReadOnlyList<AvailabilityRuleDto> Rules)
{
    public UpdateAvailabilityCommand ToCommand() => new(Version, Rules);
}

/// <param name="End">Exclusive; must be after <paramref name="Start"/>.</param>
/// <param name="Reason">Optional trainer-only note (max 200).</param>
public sealed record TimeOffRequest(DateTimeOffset Start, DateTimeOffset End, string? Reason);
