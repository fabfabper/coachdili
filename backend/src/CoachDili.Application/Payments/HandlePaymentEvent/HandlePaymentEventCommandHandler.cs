using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Payments.HandlePaymentEvent;

/// <summary>
/// Fulfils, expires and fails orders and mirrors refunds (docs/payments.md §4). Idempotent: events are delivered at
/// least once, so repeated or late events leave the state unchanged.
/// </summary>
internal sealed class HandlePaymentEventCommandHandler(IAppDbContext db, ISettingsProvider settingsProvider, TimeProvider clock)
    : ICommandHandler<HandlePaymentEventCommand>
{
    public Task<Result> Handle(HandlePaymentEventCommand command, CancellationToken cancellationToken) => command.Event switch
    {
        CheckoutSessionPaid paid => FulfilAsync(paid, cancellationToken),
        CheckoutSessionExpired expired => CloseAsync(expired.OrderId, expired.SessionId, order => order.Expire(), cancellationToken),
        CheckoutSessionPaymentFailed failed => CloseAsync(failed.OrderId, failed.SessionId, order => order.Fail(), cancellationToken),
        ChargeRefunded refunded => RefundAsync(refunded, cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command.Event.GetType().Name, "Unknown payment event."),
    };

    private async Task<Result> FulfilAsync(CheckoutSessionPaid paid, CancellationToken cancellationToken)
    {
        var order = await FindOrderAsync(paid.OrderId, paid.SessionId, cancellationToken);
        if (order is null)
        {
            return NotFound(paid.OrderId, paid.SessionId);
        }

        if (order.Status == OrderStatus.Paid)
        {
            return Result.Success();
        }

        // The amount must match the order snapshot; the event's amount alone is never trusted.
        var now = clock.GetUtcNow();
        var marked = order.MarkPaid(paid.PaymentIntentId, paid.AmountTotal, now);
        if (marked.IsFailure)
        {
            return marked;
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var today = settings.Today(now);
        var clientPackage = ClientPackage.CreateFromOrder(order, now, today);
        db.ClientPackages.Add(clientPackage);
        db.Payments.Add(Payment.RecordStripe(order, clientPackage, today));
        return Result.Success();
    }

    private async Task<Result> CloseAsync(Guid? orderId, string sessionId, Func<Order, Result> close, CancellationToken cancellationToken)
    {
        var order = await FindOrderAsync(orderId, sessionId, cancellationToken);
        if (order is null)
        {
            return NotFound(orderId, sessionId);
        }

        // Already closed or paid (e.g. cancelled by the client, then expired by Stripe): nothing to do.
        return order.IsPending ? close(order) : Result.Success();
    }

    private async Task<Result> RefundAsync(ChargeRefunded refunded, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.SingleOrDefaultAsync(p => p.StripePaymentIntentId == refunded.PaymentIntentId, cancellationToken);
        return payment is null
            ? PaymentErrors.NotFoundForPaymentIntent(refunded.PaymentIntentId)
            : payment.ApplyRefund(refunded.AmountRefunded);
    }

    private Task<Order?> FindOrderAsync(Guid? orderId, string sessionId, CancellationToken cancellationToken)
    {
        if (orderId is { } raw)
        {
            var id = OrderId.From(raw);
            return db.Orders.SingleOrDefaultAsync(o => o.Id == id, cancellationToken);
        }

        return db.Orders.SingleOrDefaultAsync(o => o.StripeCheckoutSessionId == sessionId, cancellationToken);
    }

    private static Error NotFound(Guid? orderId, string sessionId) =>
        orderId is { } id ? OrderErrors.NotFound(id) : OrderErrors.SessionNotFound(sessionId);
}
