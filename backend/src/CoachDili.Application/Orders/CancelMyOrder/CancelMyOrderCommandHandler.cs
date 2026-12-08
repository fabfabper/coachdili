using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Appointments;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Orders.CancelMyOrder;

internal sealed class CancelMyOrderCommandHandler(IAppDbContext db, ICurrentUser currentUser, IPaymentGateway paymentGateway)
    : ICommandHandler<CancelMyOrderCommand>
{
    public async Task<Result> Handle(CancelMyOrderCommand command, CancellationToken cancellationToken)
    {
        var id = OrderId.From(command.OrderId);
        var clientId = currentUser.ClientId is { } raw ? ClientId.From(raw) : (ClientId?)null;
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.ClientId == clientId, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound(command.OrderId);
        }

        // Repeated calls (e.g. reloading the cancel page) succeed.
        if (order.Status == OrderStatus.Cancelled)
        {
            return Result.Success();
        }

        if (!order.IsPending)
        {
            return OrderErrors.NotPending;
        }

        if (order.StripeCheckoutSessionId is { } sessionId)
        {
            var expired = await paymentGateway.ExpireCheckoutSessionAsync(sessionId, cancellationToken);
            if (expired.IsFailure)
            {
                // Not open any more: it was just paid or expired; the webhook will update the order.
                return expired.Error == PaymentGatewayErrors.CheckoutSessionNotOpen ? OrderErrors.NotPending : expired;
            }
        }

        var cancelled = order.Cancel();
        await db.ReleaseHoldAsync(order, cancellationToken);
        return cancelled;
    }
}
