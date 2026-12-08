using CoachDili.Application.Abstractions.Data;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Payments;

/// <summary>Outstanding amounts (docs/domain.md §4.3), computed in SQL.</summary>
internal static class Outstanding
{
    /// <summary>Net amounts (amount − refunds) of the non-voided payments; the counterpart of <see cref="Payment.NetAmount"/>.</summary>
    public static IQueryable<decimal> NetAmounts(this IQueryable<Payment> payments) =>
        payments.Where(p => !p.IsVoided).Select(p => p.Amount.Amount - p.RefundedAmount.Amount);

    /// <summary>Sum of the outstanding amounts of the client's ClientPackages that are not cancelled.</summary>
    public static async Task<decimal> ForClientAsync(IAppDbContext db, ClientId clientId, CancellationToken cancellationToken)
    {
        var openPackages = db.ClientPackages.Where(p => p.ClientId == clientId && p.CancelledAt == null);

        var prices = await openPackages.SumAsync(p => p.Price.Amount, cancellationToken);
        var paid = await db.Payments
            .Where(p => p.ClientId == clientId && openPackages.Any(cp => cp.Id == p.ClientPackageId))
            .NetAmounts()
            .SumAsync(cancellationToken);

        return prices - paid;
    }
}
