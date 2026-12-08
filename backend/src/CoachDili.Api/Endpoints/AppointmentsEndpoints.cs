using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Appointments;
using CoachDili.Application.Appointments.CancelAppointment;
using CoachDili.Application.Appointments.CancelAppointmentLate;
using CoachDili.Application.Appointments.CompleteAppointment;
using CoachDili.Application.Appointments.CreateAppointment;
using CoachDili.Application.Appointments.GetAppointmentById;
using CoachDili.Application.Appointments.GetAppointments;
using CoachDili.Application.Appointments.GetAppointmentsToReview;
using CoachDili.Application.Appointments.MarkAppointmentNoShow;
using CoachDili.Application.Appointments.RescheduleAppointment;
using CoachDili.Domain.Abstractions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

/// <summary>Appointments managed by the trainer (docs/domain.md §4.6).</summary>
internal sealed class AppointmentsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trainer/appointments")
            .WithTags("Appointments")
            .RequireAuthorization(Policies.Trainer);

        group.MapGet("/", async Task<Results<Ok<IReadOnlyList<AppointmentDto>>, ProblemHttpResult>> (
                DateOnly? from,
                DateOnly? to,
                Guid? clientId,
                IQueryHandler<GetAppointmentsQuery, IReadOnlyList<AppointmentDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetAppointmentsQuery(from, to, clientId), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetAppointments");

        group.MapGet("/to-review", async Task<Results<Ok<PagedList<AppointmentDto>>, ProblemHttpResult>> (
                int? page,
                int? pageSize,
                IQueryHandler<GetAppointmentsToReviewQuery, PagedList<AppointmentDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(
                    new GetAppointmentsToReviewQuery(page ?? 1, pageSize ?? Paging.DefaultPageSize), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetAppointmentsToReview");

        group.MapGet("/{id:guid}", async Task<Results<Ok<AppointmentDto>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetAppointmentByIdQuery, AppointmentDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetAppointmentByIdQuery(id), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetAppointmentById");

        group.MapPost("/", async Task<Results<Created<IdResponse>, ProblemHttpResult>> (
                CreateAppointmentRequest request,
                ICommandHandler<CreateAppointmentCommand, Guid> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/trainer/appointments/{result.Value}", new IdResponse(result.Value))
                    : result.ToProblem();
            })
            .WithName("CreateAppointment");

        group.MapPost("/{id:guid}/reschedule", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                RescheduleAppointmentRequest request,
                ICommandHandler<RescheduleAppointmentCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(
                    new RescheduleAppointmentCommand(id, request.Start, request.Version, request.AllowRuleOverride), cancellationToken)))
            .WithName("RescheduleAppointment");

        group.MapPost("/{id:guid}/cancel", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                CancelAppointmentRequest request,
                ICommandHandler<CancelAppointmentCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new CancelAppointmentCommand(id, request.Reason, request.Version), cancellationToken)))
            .WithName("CancelAppointment");

        group.MapPost("/{id:guid}/late-cancel", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                CancelAppointmentRequest request,
                ICommandHandler<CancelAppointmentLateCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new CancelAppointmentLateCommand(id, request.Reason, request.Version), cancellationToken)))
            .WithName("CancelAppointmentLate");

        group.MapPost("/{id:guid}/complete", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                AppointmentVersionRequest request,
                ICommandHandler<CompleteAppointmentCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new CompleteAppointmentCommand(id, request.Version), cancellationToken)))
            .WithName("CompleteAppointment");

        group.MapPost("/{id:guid}/no-show", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                AppointmentVersionRequest request,
                ICommandHandler<MarkAppointmentNoShowCommand> handler,
                CancellationToken cancellationToken) =>
                ToNoContent(await handler.Handle(new MarkAppointmentNoShowCommand(id, request.Version), cancellationToken)))
            .WithName("MarkAppointmentNoShow");
    }

    private static Results<NoContent, ProblemHttpResult> ToNoContent(Result result) =>
        result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
}

/// <param name="DurationMinutes">15–240, multiple of 15; must match the package's session duration.</param>
/// <param name="ClientPackageId">Package whose credit is used; omitted = the soonest-expiring usable package.</param>
/// <param name="WithoutPackage">Not covered by a package (no credit used).</param>
/// <param name="AllowRuleOverride">Ignore buffer, availability and time off (a real overlap is never allowed).</param>
public sealed record CreateAppointmentRequest(
    Guid ClientId,
    DateTimeOffset Start,
    int DurationMinutes,
    Guid? ClientPackageId,
    bool WithoutPackage,
    string? Location,
    bool AllowRuleOverride)
{
    public CreateAppointmentCommand ToCommand() =>
        new(ClientId, Start, DurationMinutes, ClientPackageId, WithoutPackage, Location, AllowRuleOverride);
}

/// <param name="AllowRuleOverride">Ignore buffer, availability and time off (a real overlap is never allowed).</param>
public sealed record RescheduleAppointmentRequest(DateTimeOffset Start, uint Version, bool AllowRuleOverride);

/// <param name="Reason">Optional, max 500.</param>
public sealed record CancelAppointmentRequest(string? Reason, uint Version);

public sealed record AppointmentVersionRequest(uint Version);
