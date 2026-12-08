using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Common;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Me.GetMyPayments;

internal sealed class GetMyPaymentsQueryHandler(IAppDbContext db, ICurrentUser currentUser)
    : IQueryHandler<GetMyPaymentsQuery, PagedList<MyPaymentDto>>
{
    public async Task<Result<PagedList<MyPaymentDto>>> Handle(GetMyPaymentsQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.ClientId is not { } rawClientId)
        {
            return ClientErrors.NotFound(Guid.Empty);
        }

        var clientId = ClientId.From(rawClientId);
        var payments = db.Payments
            .AsNoTracking()
            .Where(p => p.ClientId == clientId && !p.IsVoided)
            .OrderByDescending(p => p.PaidAt)
            .ThenByDescending(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .Select(p => new MyPaymentDto(
                p.Id.Value,
                p.ClientPackageId == null ? null : p.ClientPackageId.Value.Value,
                db.ClientPackages.Where(cp => cp.Id == p.ClientPackageId).Select(cp => cp.Name).FirstOrDefault(),
                new MoneyDto(p.Amount.Amount, p.Amount.Currency),
                new MoneyDto(p.RefundedAmount.Amount, p.RefundedAmount.Currency),
                p.Method,
                p.PaidAt));

        return await payments.ToPagedListAsync(query.Page, query.PageSize, cancellationToken);
    }
}
