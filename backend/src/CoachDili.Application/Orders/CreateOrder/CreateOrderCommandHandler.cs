using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Orders.CreateOrder;

/// <summary>
/// Creates the order and its checkout session (docs/payments.md §3). If the provider fails, nothing is saved and
/// <c>Payments.ProviderUnavailable</c> is returned.
/// </summary>
internal sealed class CreateOrderCommandHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    ISettingsProvider settingsProvider,
    IPaymentGateway paymentGateway,
    TimeProvider clock)
    : ICommandHandler<CreateOrderCommand, CreateOrderResponse>
{
    public async Task<Result<CreateOrderResponse>> Handle(CreateOrderCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.ClientId is not { } rawClientId)
        {
            return ClientErrors.NotFound(Guid.Empty);
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        if (!settings.Payments.OnlinePaymentsEnabled)
        {
            return OrderErrors.OnlinePaymentsDisabled;
        }

        var clientId = ClientId.From(rawClientId);
        var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == clientId, cancellationToken);
        if (client is null)
        {
            return ClientErrors.NotFound(rawClientId);
        }

        var packageId = PackageId.From(command.PackageId);
        var package = await db.Packages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == packageId, cancellationToken);
        if (package is null)
        {
            return PackageErrors.NotFound(command.PackageId);
        }

        var created = Order.BuyProduct(client, package, clock.GetUtcNow(), TimeSpan.FromMinutes(settings.Payments.CheckoutTimeoutMinutes));
        if (created.IsFailure)
        {
            return created.Error;
        }

        var order = created.Value;
        var session = await paymentGateway.CreateCheckoutSessionAsync(
            new CheckoutSessionRequest(
                order.Id.Value,
                new CheckoutCustomer(client.Id.Value, client.Email, $"{client.FirstName} {client.LastName}"),
                order.ProductName,
                order.Amount,
                client.PreferredLanguage,
                order.ExpiresAt),
            cancellationToken);
        if (session.IsFailure)
        {
            return session.Error;
        }

        order.AttachCheckoutSession(session.Value.SessionId);
        db.Orders.Add(order);
        return new CreateOrderResponse(order.Id.Value, session.Value.Url);
    }
}
