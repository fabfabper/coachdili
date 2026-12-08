using System.Linq.Expressions;
using CoachDili.Application.Common;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;

namespace CoachDili.Application.ClientPackages;

/// <summary>A product sold to a client, with credits and validity (dates in the practice time zone, inclusive).</summary>
/// <param name="ValidUntil">Null = never expires.</param>
/// <param name="PaidAmount">Net sum (amount − refunds) of the non-voided payments linked to it, like <see cref="Payment.NetAmount"/>.</param>
/// <param name="OutstandingAmount"><c>Price − PaidAmount</c>; negative = overpaid.</param>
/// <param name="Version">Send back with extend/cancel (optimistic concurrency).</param>
public sealed record ClientPackageDto(
    Guid Id,
    Guid ClientId,
    Guid PackageId,
    PackageKind Kind,
    string Name,
    int SessionCount,
    int SessionDurationMinutes,
    MoneyDto Price,
    MoneyDto PaidAmount,
    MoneyDto OutstandingAmount,
    ClientPackageSource Source,
    DateTimeOffset SoldAt,
    DateOnly ValidFrom,
    DateOnly? ValidUntil,
    int UsedCredits,
    int RemainingCredits,
    ClientPackageStatus Status,
    DateTimeOffset? CancelledAt,
    uint Version)
{
    /// <summary>Mirrors <see cref="ClientPackage.GetStatus"/> so the status can be computed in SQL.</summary>
    internal static Expression<Func<ClientPackage, ClientPackageDto>> Projection(DateOnly today, IQueryable<Payment> payments) => p => new ClientPackageDto(
        p.Id.Value,
        p.ClientId.Value,
        p.PackageId.Value,
        p.Kind,
        p.Name,
        p.SessionCount,
        p.SessionDurationMinutes,
        new MoneyDto(p.Price.Amount, p.Price.Currency),
        new MoneyDto(payments.Where(x => x.ClientPackageId == p.Id && !x.IsVoided).Sum(x => x.Amount.Amount - x.RefundedAmount.Amount), p.Price.Currency),
        new MoneyDto(p.Price.Amount - payments.Where(x => x.ClientPackageId == p.Id && !x.IsVoided).Sum(x => x.Amount.Amount - x.RefundedAmount.Amount), p.Price.Currency),
        p.Source,
        p.SoldAt,
        p.ValidFrom,
        p.ValidUntil,
        p.UsedCredits,
        p.UsedCredits >= p.SessionCount ? 0 : p.SessionCount - p.UsedCredits,
        p.CancelledAt != null ? ClientPackageStatus.Cancelled
            : p.UsedCredits >= p.SessionCount ? ClientPackageStatus.Exhausted
            : p.ValidUntil != null && p.ValidUntil < today ? ClientPackageStatus.Expired
            : ClientPackageStatus.Active,
        p.CancelledAt,
        p.Version);
}
