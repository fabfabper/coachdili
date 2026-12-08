using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Orders.GetOrders;
using CoachDili.Domain.Orders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

/// <summary>Online orders for the trainer (docs/payments.md).</summary>
internal sealed class OrdersEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trainer/orders")
            .WithTags("Orders")
            .RequireAuthorization(Policies.Trainer);

        group.MapGet("/", async Task<Results<Ok<PagedList<OrderListItemDto>>, ProblemHttpResult>> (
                OrderStatus? status,
                Guid? clientId,
                DateOnly? from,
                DateOnly? to,
                int? page,
                int? pageSize,
                IQueryHandler<GetOrdersQuery, PagedList<OrderListItemDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var query = new GetOrdersQuery(status, clientId, from, to, page ?? 1, pageSize ?? Paging.DefaultPageSize);
                var result = await handler.Handle(query, cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetOrders");
    }
}
