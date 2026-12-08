using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Payments;

namespace CoachDili.Application.Payments.RecordPayment;

/// <param name="Amount">Amount in the practice currency.</param>
/// <param name="ClientPackageId">Optional ClientPackage of the same client the payment is for.</param>
public sealed record RecordPaymentCommand(
    Guid ClientId,
    Guid? ClientPackageId,
    decimal Amount,
    PaymentMethod Method,
    DateOnly PaidAt,
    string? Note) : ICommand<Guid>;
