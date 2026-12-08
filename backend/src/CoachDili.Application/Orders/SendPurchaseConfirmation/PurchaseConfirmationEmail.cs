using CoachDili.Application.Abstractions.Email;
using CoachDili.Domain.Common;

namespace CoachDili.Application.Orders.SendPurchaseConfirmation;

/// <param name="ValidUntil">Last valid day; null = never expires.</param>
public sealed record PurchaseConfirmationEmail(
    string FirstName,
    string ProductName,
    int SessionCount,
    Money Amount,
    DateOnly? ValidUntil) : IEmailModel;
