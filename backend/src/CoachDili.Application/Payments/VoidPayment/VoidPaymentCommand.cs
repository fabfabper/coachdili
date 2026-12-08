using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Payments.VoidPayment;

public sealed record VoidPaymentCommand(Guid PaymentId, string? Reason) : ICommand;
