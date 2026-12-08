using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Payments;
using CoachDili.Application.Payments.GetClientPayments;
using CoachDili.Application.Payments.RecordPayment;
using CoachDili.Application.Payments.VoidPayment;
using CoachDili.Domain.Payments;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

/// <summary>Manual payments recorded by the trainer (docs/domain.md §4.5).</summary>
internal sealed class PaymentsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trainer")
            .WithTags("Payments")
            .RequireAuthorization(Policies.Trainer);

        group.MapGet("/clients/{clientId:guid}/payments", async Task<Results<Ok<PagedList<PaymentDto>>, ProblemHttpResult>> (
                Guid clientId,
                int? page,
                int? pageSize,
                IQueryHandler<GetClientPaymentsQuery, PagedList<PaymentDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var query = new GetClientPaymentsQuery(clientId, page ?? 1, pageSize ?? Paging.DefaultPageSize);
                var result = await handler.Handle(query, cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetClientPayments");

        group.MapPost("/clients/{clientId:guid}/payments", async Task<Results<Created<IdResponse>, ProblemHttpResult>> (
                Guid clientId,
                RecordPaymentRequest request,
                ICommandHandler<RecordPaymentCommand, Guid> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(clientId), cancellationToken);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/trainer/clients/{clientId}/payments", new IdResponse(result.Value))
                    : result.ToProblem();
            })
            .WithName("RecordPayment");

        group.MapPost("/payments/{id:guid}/void", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid id,
                VoidPaymentRequest request,
                ICommandHandler<VoidPaymentCommand> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new VoidPaymentCommand(id, request.Reason), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .WithName("VoidPayment");
    }
}

/// <param name="Amount">Amount in the practice currency.</param>
/// <param name="Method">Any method except <c>Stripe</c> (Stripe payments are created by webhooks only).</param>
/// <param name="PaidAt">Date of payment (practice time zone), not in the future.</param>
/// <param name="ClientPackageId">Optional ClientPackage of the same client.</param>
public sealed record RecordPaymentRequest(
    decimal Amount,
    PaymentMethod Method,
    DateOnly PaidAt,
    Guid? ClientPackageId,
    string? Note)
{
    public RecordPaymentCommand ToCommand(Guid clientId) => new(clientId, ClientPackageId, Amount, Method, PaidAt, Note);
}

public sealed record VoidPaymentRequest(string? Reason);
