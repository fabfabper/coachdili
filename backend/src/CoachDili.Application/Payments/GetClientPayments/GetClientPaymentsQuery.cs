using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;

namespace CoachDili.Application.Payments.GetClientPayments;

/// <summary>Payments of a client (voided ones included), newest payment date first.</summary>
public sealed record GetClientPaymentsQuery(Guid ClientId, int Page = 1, int PageSize = Paging.DefaultPageSize)
    : IQuery<PagedList<PaymentDto>>;
