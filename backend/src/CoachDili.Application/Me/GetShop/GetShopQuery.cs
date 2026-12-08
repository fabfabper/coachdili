using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Me.GetShop;

/// <summary>Active products that are available online, in shop order. 409 while online payments are disabled.</summary>
public sealed record GetShopQuery : IQuery<IReadOnlyList<ShopItemDto>>;
