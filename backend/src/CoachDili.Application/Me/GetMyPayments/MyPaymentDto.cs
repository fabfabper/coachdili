using CoachDili.Application.Common;
using CoachDili.Domain.Payments;

namespace CoachDili.Application.Me.GetMyPayments;

/// <summary>Client view of an own payment (no trainer note).</summary>
/// <param name="ClientPackageName">Name of the ClientPackage the payment is for, if any.</param>
/// <param name="PaidAt">Date of payment (practice time zone).</param>
public sealed record MyPaymentDto(
    Guid Id,
    Guid? ClientPackageId,
    string? ClientPackageName,
    MoneyDto Amount,
    MoneyDto RefundedAmount,
    PaymentMethod Method,
    DateOnly PaidAt);
