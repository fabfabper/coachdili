using System.Net;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace CoachDili.Infrastructure.Payments;

/// <summary>Stripe Checkout via Stripe.net (docs/payments.md §3). Only email, name and client id are sent about a client.</summary>
internal sealed partial class StripePaymentGateway(
    StripeClient stripe,
    AppDbContext dbContext,
    IOptions<StripeOptions> options,
    IOptions<AppOptions> appOptions,
    TimeProvider clock,
    ILogger<StripePaymentGateway> logger) : IPaymentGateway
{
    public async Task<Result<CheckoutSession>> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.SecretKey))
        {
            LogNotConfigured(logger);
            return PaymentGatewayErrors.ProviderUnavailable;
        }

        try
        {
            var customerId = await GetOrCreateCustomerAsync(request.Customer, cancellationToken);
            var metadata = new Dictionary<string, string>
            {
                [StripeEventMapper.OrderIdMetadataKey] = request.OrderId.ToString(),
                [StripeEventMapper.ClientIdMetadataKey] = request.Customer.ClientId.ToString(),
            };
            var sessionOptions = new SessionCreateOptions
            {
                Mode = "payment",
                Customer = customerId,
                ClientReferenceId = request.OrderId.ToString(),
                Metadata = metadata,
                PaymentIntentData = new SessionPaymentIntentDataOptions { Metadata = new Dictionary<string, string>(metadata) },
                LineItems =
                [
                    new SessionLineItemOptions
                    {
                        Quantity = 1,
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = request.Amount.Currency.ToLowerInvariant(),
                            UnitAmount = StripeAmounts.ToMinorUnits(request.Amount),
                            ProductData = new SessionLineItemPriceDataProductDataOptions { Name = request.ProductName },
                        },
                    },
                ],
                Locale = request.Language.ToCode(),
                ExpiresAt = ExpiresAt(request.ExpiresAt).UtcDateTime,
                SuccessUrl = CheckoutUrls.Success(appOptions.Value, request.OrderId).ToString(),
                CancelUrl = CheckoutUrls.Cancelled(appOptions.Value, request.OrderId).ToString(),
            };

            var session = await stripe.V1.Checkout.Sessions.CreateAsync(
                sessionOptions,
                new RequestOptions { IdempotencyKey = $"checkout-{request.OrderId}" },
                cancellationToken);
            return new CheckoutSession(session.Id, new Uri(session.Url));
        }
        catch (Exception exception) when (exception is StripeException or HttpRequestException)
        {
            LogRequestFailed(logger, "CreateCheckoutSession", exception.GetType().Name, (exception as StripeException)?.StripeError?.Code);
            return PaymentGatewayErrors.ProviderUnavailable;
        }
    }

    public async Task<Result> ExpireCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.SecretKey))
        {
            LogNotConfigured(logger);
            return PaymentGatewayErrors.ProviderUnavailable;
        }

        try
        {
            await stripe.V1.Checkout.Sessions.ExpireAsync(sessionId, options: null, requestOptions: null, cancellationToken);
            return Result.Success();
        }
        catch (StripeException exception) when (exception.HttpStatusCode == HttpStatusCode.BadRequest)
        {
            // Only open sessions can be expired; a completed one is fulfilled through its webhook.
            return PaymentGatewayErrors.CheckoutSessionNotOpen;
        }
        catch (Exception exception) when (exception is StripeException or HttpRequestException)
        {
            LogRequestFailed(logger, "ExpireCheckoutSession", exception.GetType().Name, (exception as StripeException)?.StripeError?.Code);
            return PaymentGatewayErrors.ProviderUnavailable;
        }
    }

    // Stripe requires expires_at at least 30 minutes after the request reaches it; the order's timeout is measured
    // from slightly earlier, so the minimum timeout would be rejected without this margin. A session that outlives its
    // order is harmless: late payments are still fulfilled (docs/domain.md §4.4).
    private DateTimeOffset ExpiresAt(DateTimeOffset requested)
    {
        var earliest = clock.GetUtcNow() + TimeSpan.FromMinutes(31);
        return requested > earliest ? requested : earliest;
    }

    private async Task<string> GetOrCreateCustomerAsync(CheckoutCustomer customer, CancellationToken cancellationToken)
    {
        var clientId = ClientId.From(customer.ClientId);
        var existing = await FindCustomerIdAsync(clientId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var created = await stripe.V1.Customers.CreateAsync(
            new CustomerCreateOptions
            {
                Email = customer.Email,
                Name = customer.FullName,
                Metadata = new Dictionary<string, string> { [StripeEventMapper.ClientIdMetadataKey] = customer.ClientId.ToString() },
            },
            new RequestOptions { IdempotencyKey = $"customer-{customer.ClientId}" },
            cancellationToken);

        // Saved right away (not with the caller's unit of work), so a failed checkout does not lose the mapping.
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO app.stripe_customers (client_id, customer_id, created_at)
            VALUES ({customer.ClientId}, {created.Id}, {clock.GetUtcNow()})
            ON CONFLICT (client_id) DO NOTHING
            """,
            cancellationToken);

        // On a concurrent first checkout the other request may have won.
        return await FindCustomerIdAsync(clientId, cancellationToken) ?? created.Id;
    }

    private Task<string?> FindCustomerIdAsync(ClientId clientId, CancellationToken cancellationToken) =>
        dbContext.StripeCustomers
            .AsNoTracking()
            .Where(c => c.ClientId == clientId)
            .Select(c => c.CustomerId)
            .SingleOrDefaultAsync(cancellationToken);

    [LoggerMessage(Level = LogLevel.Error, Message = "Stripe is not configured (Stripe:SecretKey is missing).")]
    private static partial void LogNotConfigured(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Stripe request {Operation} failed with {ExceptionType} (code {StripeErrorCode}).")]
    private static partial void LogRequestFailed(ILogger logger, string operation, string exceptionType, string? stripeErrorCode);
}
