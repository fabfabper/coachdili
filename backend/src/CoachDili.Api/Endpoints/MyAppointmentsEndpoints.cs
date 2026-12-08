using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Appointments.BookAppointment;
using CoachDili.Application.Appointments.CancelMyAppointment;
using CoachDili.Application.Appointments.GetMyAppointments;
using CoachDili.Application.Appointments.StartBookAndPay;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

/// <summary>The signed-in client's own appointments (docs/domain.md §5).</summary>
internal sealed class MyAppointmentsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me/appointments")
            .WithTags("Me")
            .RequireAuthorization(Policies.Client);

        group.MapGet("/", async Task<Results<Ok<PagedList<MyAppointmentDto>>, ProblemHttpResult>> (
                bool? upcoming,
                int? page,
                int? pageSize,
                IQueryHandler<GetMyAppointmentsQuery, PagedList<MyAppointmentDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var query = new GetMyAppointmentsQuery(upcoming ?? true, page ?? 1, pageSize ?? Paging.DefaultPageSize);
                var result = await handler.Handle(query, cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetMyAppointments");

        group.MapPost("/", async Task<Results<Created<IdResponse>, ProblemHttpResult>> (
                BookAppointmentRequest request,
                ICommandHandler<BookAppointmentCommand, Guid> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new BookAppointmentCommand(request.Start, request.ClientPackageId), cancellationToken);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/me/appointments/{result.Value}", new IdResponse(result.Value))
                    : result.ToProblem();
            })
            .WithName("BookAppointment");

        group.MapPost("/checkout", async Task<Results<Created<BookAndPayResponse>, ProblemHttpResult>> (
                BookAndPayRequest request,
                ICommandHandler<StartBookAndPayCommand, BookAndPayResponse> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new StartBookAndPayCommand(request.PackageId, request.Start), cancellationToken);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/me/orders/{result.Value.OrderId}", result.Value)
                    : result.ToProblem();
            })
            .WithName("StartBookAndPay");

        group.MapPost("/{id:guid}/cancel", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                CancelMyAppointmentRequest request,
                ICommandHandler<CancelMyAppointmentCommand> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new CancelMyAppointmentCommand(id, request.Reason), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .WithName("CancelMyAppointment");
    }
}

/// <param name="Start">One of the slots from <c>GET /api/me/slots</c>.</param>
/// <param name="ClientPackageId">Package whose credit is used; omitted = the soonest-expiring usable package.</param>
public sealed record BookAppointmentRequest(DateTimeOffset Start, Guid? ClientPackageId);

/// <param name="PackageId">An active single session that is sold online.</param>
/// <param name="Start">One of the slots from <c>GET /api/me/slots?packageId=…</c>.</param>
public sealed record BookAndPayRequest(Guid PackageId, DateTimeOffset Start);

/// <param name="Reason">Optional, max 500.</param>
public sealed record CancelMyAppointmentRequest(string? Reason);
