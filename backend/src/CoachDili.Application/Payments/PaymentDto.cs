using CoachDili.Application.Common;
using CoachDili.Domain.Payments;

namespace CoachDili.Application.Payments;

/// <param name="ClientPackageName">Name of the linked ClientPackage, if any.</param>
/// <param name="PaidAt">Date of payment (practice time zone).</param>
public sealed record PaymentDto(
    Guid Id,
    Guid ClientId,
    Guid? ClientPackageId,
    string? ClientPackageName,
    MoneyDto Amount,
    MoneyDto RefundedAmount,
    PaymentMethod Method,
    DateOnly PaidAt,
    string? Note,
    bool IsVoided,
    string? VoidReason,
    DateTimeOffset? VoidedAt,
    DateTimeOffset CreatedAt);
