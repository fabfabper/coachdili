using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Common;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Payments.GetClientPayments;

internal sealed class GetClientPaymentsQueryHandler(IAppDbContext db) : IQueryHandler<GetClientPaymentsQuery, PagedList<PaymentDto>>
{
    public async Task<Result<PagedList<PaymentDto>>> Handle(GetClientPaymentsQuery query, CancellationToken cancellationToken)
    {
        var clientId = ClientId.From(query.ClientId);
        if (!await db.Clients.AnyAsync(c => c.Id == clientId, cancellationToken))
        {
            return ClientErrors.NotFound(query.ClientId);
        }

        var payments = db.Payments
            .AsNoTracking()
            .Where(p => p.ClientId == clientId)
            .OrderByDescending(p => p.PaidAt)
            .ThenByDescending(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .Select(p => new PaymentDto(
                p.Id.Value,
                p.ClientId.Value,
                p.ClientPackageId == null ? null : p.ClientPackageId.Value.Value,
                db.ClientPackages.Where(cp => cp.Id == p.ClientPackageId).Select(cp => cp.Name).FirstOrDefault(),
                new MoneyDto(p.Amount.Amount, p.Amount.Currency),
                new MoneyDto(p.RefundedAmount.Amount, p.RefundedAmount.Currency),
                p.Method,
                p.PaidAt,
                p.Note,
                p.IsVoided,
                p.VoidReason,
                p.VoidedAt,
                p.CreatedAt));

        return await payments.ToPagedListAsync(query.Page, query.PageSize, cancellationToken);
    }
}
