using CoachDili.Application.Common;
using CoachDili.Domain.Packages;

namespace CoachDili.Application.Me.GetShop;

/// <summary>A product the client can buy online.</summary>
/// <param name="ValidityDays">Validity after purchase; null = never expires.</param>
public sealed record ShopItemDto(
    Guid Id,
    PackageKind Kind,
    string Name,
    string? Description,
    int SessionCount,
    int SessionDurationMinutes,
    MoneyDto Price,
    int? ValidityDays);
