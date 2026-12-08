using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;

namespace CoachDili.Application.Payments.HandlePaymentEvent;

/// <summary>Processes one verified payment provider event (from the webhook inbox, docs/payments.md §4).</summary>
public sealed record HandlePaymentEventCommand(PaymentEvent Event) : ICommand;
