using System.Linq.Expressions;
using CoachDili.Application.Common;
using CoachDili.Domain.Packages;

namespace CoachDili.Application.Packages;

/// <summary>Trainer view of a product (package or single session).</summary>
/// <param name="ValidityDays">Null = ClientPackages of this product never expire.</param>
public sealed record PackageDto(
    Guid Id,
    PackageKind Kind,
    string Name,
    string? Description,
    int SessionCount,
    int SessionDurationMinutes,
    MoneyDto Price,
    int? ValidityDays,
    bool IsActive,
    bool IsAvailableOnline,
    int SortOrder,
    DateTimeOffset CreatedAt)
{
    internal static readonly Expression<Func<Package, PackageDto>> Projection = p => new PackageDto(
        p.Id.Value,
        p.Kind,
        p.Name,
        p.Description,
        p.SessionCount,
        p.SessionDurationMinutes,
        new MoneyDto(p.Price.Amount, p.Price.Currency),
        p.ValidityDays,
        p.IsActive,
        p.IsAvailableOnline,
        p.SortOrder,
        p.CreatedAt);
}
