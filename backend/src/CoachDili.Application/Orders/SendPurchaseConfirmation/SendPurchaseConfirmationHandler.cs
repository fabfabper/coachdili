using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Orders.Events;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Orders.SendPurchaseConfirmation;

/// <summary>Emails the client a confirmation when an online order is paid (sent via the outbox after commit).</summary>
internal sealed class SendPurchaseConfirmationHandler(IAppDbContext db, IEmailSender emailSender) : IDomainEventHandler<OrderPaid>
{
    public async Task Handle(OrderPaid domainEvent, CancellationToken cancellationToken)
    {
        var client = await db.Clients.AsNoTracking().SingleAsync(c => c.Id == domainEvent.ClientId, cancellationToken);
        var clientPackage = await db.ClientPackages.AsNoTracking()
            .SingleAsync(p => p.OrderId == domainEvent.OrderId, cancellationToken);

        emailSender.Enqueue(
            client.Email,
            client.PreferredLanguage,
            new PurchaseConfirmationEmail(client.FirstName, clientPackage.Name, clientPackage.SessionCount, clientPackage.Price, clientPackage.ValidUntil));
    }
}
