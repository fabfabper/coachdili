using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Payments.HandlePaymentEvent;

/// <summary>
/// Routes payment events to the order and payment use cases. Orders arrive with M3-6, which implements fulfilment,
/// expiry/failure handling and refunds here; until then there is nothing to update.
/// </summary>
internal sealed class HandlePaymentEventCommandHandler : ICommandHandler<HandlePaymentEventCommand>
{
    public Task<Result> Handle(HandlePaymentEventCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(command.Event switch
        {
            CheckoutSessionPaid or CheckoutSessionExpired or CheckoutSessionPaymentFailed or ChargeRefunded => Result.Success(),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command.Event.GetType().Name, "Unknown payment event."),
        });
}
