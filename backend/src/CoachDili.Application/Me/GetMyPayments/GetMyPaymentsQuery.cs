using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;

namespace CoachDili.Application.Me.GetMyPayments;

/// <summary>The signed-in client's payments, newest first. Voided payments are corrections and are not shown.</summary>
public sealed record GetMyPaymentsQuery(int Page = 1, int PageSize = Paging.DefaultPageSize) : IQuery<PagedList<MyPaymentDto>>;
