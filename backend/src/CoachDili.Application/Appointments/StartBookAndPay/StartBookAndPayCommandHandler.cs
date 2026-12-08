using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.StartBookAndPay;

/// <summary>
/// Creates the slot hold, the <see cref="OrderPurpose.BookAndPay"/> order and its checkout session (docs/payments.md §3).
/// If the provider fails, nothing is saved.
/// </summary>
internal sealed class StartBookAndPayCommandHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    ISettingsProvider settingsProvider,
    IPaymentGateway paymentGateway,
    TimeProvider clock)
    : ICommandHandler<StartBookAndPayCommand, BookAndPayResponse>
{
    public async Task<Result<BookAndPayResponse>> Handle(StartBookAndPayCommand command, CancellationToken cancellationToken)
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

        var now = clock.GetUtcNow();
        var timeout = TimeSpan.FromMinutes(settings.Payments.CheckoutTimeoutMinutes);
        var hold = Appointment.HoldForPayment(client, command.Start, package.SessionDurationMinutes, now, timeout);
        if (hold.IsFailure)
        {
            return hold.Error;
        }

        var created = Order.BookAndPay(client, package, hold.Value, now, timeout);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var released = await CancelPendingBookAndPayAsync(clientId, cancellationToken);
        if (released.IsFailure)
        {
            return released.Error;
        }

        var appointment = hold.Value;
        var allowed = await db.CheckClientBookingAsync(
            settings, clientId, appointment.Start, appointment.DurationMinutes, now, cancellationToken, released.Value);
        if (allowed.IsFailure)
        {
            return allowed.Error;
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
        db.Appointments.Add(appointment);
        db.Orders.Add(order);
        return new BookAndPayResponse(order.Id.Value, appointment.Id.Value, session.Value.Url, appointment.HoldExpiresAt!.Value);
    }

    /// <summary>
    /// A client has at most one pending book &amp; pay (docs/domain.md §4.4): the previous one is cancelled and its hold
    /// released. Returns the released holds. A session that is no longer open (just paid or expired) is left to its webhook.
    /// </summary>
    private async Task<Result<IReadOnlyCollection<AppointmentId>>> CancelPendingBookAndPayAsync(
        ClientId clientId,
        CancellationToken cancellationToken)
    {
        var pending = await db.Orders
            .Where(o => o.ClientId == clientId && o.Purpose == OrderPurpose.BookAndPay && o.Status == OrderStatus.Pending)
            .ToListAsync(cancellationToken);

        var released = new List<AppointmentId>();
        foreach (var order in pending)
        {
            if (order.StripeCheckoutSessionId is { } sessionId)
            {
                var expired = await paymentGateway.ExpireCheckoutSessionAsync(sessionId, cancellationToken);
                if (expired.IsFailure && expired.Error != PaymentGatewayErrors.CheckoutSessionNotOpen)
                {
                    return expired.Error;
                }

                if (expired.IsFailure)
                {
                    continue;
                }
            }

            order.Cancel();
            await db.ReleaseHoldAsync(order, cancellationToken);
            if (order.AppointmentId is { } appointmentId)
            {
                released.Add(appointmentId);
            }
        }

        return released;
    }
}
