using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Orders.Events;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Orders.SendPurchaseConfirmation;

/// <summary>Emails the client a confirmation when a product bought online is paid (sent via the outbox after commit).</summary>
internal sealed class SendPurchaseConfirmationHandler(IAppDbContext db, IEmailSender emailSender) : IDomainEventHandler<OrderPaid>
{
    public async Task Handle(OrderPaid domainEvent, CancellationToken cancellationToken)
    {
        // Book & pay is confirmed by the booking email (or the late payment email) instead.
        var purpose = await db.Orders.Where(o => o.Id == domainEvent.OrderId).Select(o => o.Purpose).SingleAsync(cancellationToken);
        if (purpose == OrderPurpose.BookAndPay)
        {
            return;
        }

        var client = await db.Clients.AsNoTracking().SingleAsync(c => c.Id == domainEvent.ClientId, cancellationToken);
        var clientPackage = await db.ClientPackages.AsNoTracking()
            .SingleAsync(p => p.OrderId == domainEvent.OrderId, cancellationToken);

        emailSender.Enqueue(
            client.Email,
            client.PreferredLanguage,
            new PurchaseConfirmationEmail(client.FirstName, clientPackage.Name, clientPackage.SessionCount, clientPackage.Price, clientPackage.ValidUntil));
    }
}
