using CoachDili.Application.ClientPackages;
using CoachDili.Application.Common;
using CoachDili.Domain.Packages;

namespace CoachDili.Application.Me.GetMyPackages;

/// <summary>Client view of an own ClientPackage (no trainer-only fields).</summary>
/// <param name="ValidFrom">First valid day (practice time zone).</param>
/// <param name="ValidUntil">Last valid day (inclusive); null = never expires.</param>
/// <param name="OutstandingAmount"><c>Price − PaidAmount</c>; negative = overpaid.</param>
public sealed record MyPackageDto(
    Guid Id,
    PackageKind Kind,
    string Name,
    int SessionCount,
    int SessionDurationMinutes,
    DateOnly ValidFrom,
    DateOnly? ValidUntil,
    int UsedCredits,
    int RemainingCredits,
    ClientPackageStatus Status,
    MoneyDto Price,
    MoneyDto PaidAmount,
    MoneyDto OutstandingAmount,
    DateTimeOffset SoldAt)
{
    internal static MyPackageDto From(ClientPackageDto p) => new(
        p.Id,
        p.Kind,
        p.Name,
        p.SessionCount,
        p.SessionDurationMinutes,
        p.ValidFrom,
        p.ValidUntil,
        p.UsedCredits,
        p.RemainingCredits,
        p.Status,
        p.Price,
        p.PaidAmount,
        p.OutstandingAmount,
        p.SoldAt);
}
