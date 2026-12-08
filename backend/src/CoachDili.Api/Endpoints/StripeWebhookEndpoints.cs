using System.Text;
using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Domain.Abstractions;
using CoachDili.Infrastructure.Payments;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

/// <summary>
/// Stripe webhooks (docs/payments.md §4): anonymous, no antiforgery, signature-verified. Verified events are stored in
/// the inbox and acknowledged immediately; they are processed in the background.
/// </summary>
internal sealed class StripeWebhookEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/webhooks/stripe", async Task<Results<Ok, ProblemHttpResult>> (
                HttpRequest request,
                IStripeWebhookInbox inbox,
                CancellationToken cancellationToken) =>
            {
                // The signature covers the exact bytes, so the body is read raw (no model binding).
                using var reader = new StreamReader(request.Body, Encoding.UTF8);
                var payload = await reader.ReadToEndAsync(cancellationToken);
                var result = await inbox.ReceiveAsync(payload, request.Headers["Stripe-Signature"].ToString(), cancellationToken);

                return result switch
                {
                    StripeWebhookResult.Accepted or StripeWebhookResult.Duplicate => TypedResults.Ok(),
                    StripeWebhookResult.InvalidSignature => Result.Failure(ApiErrors.WebhookSignatureInvalid).ToProblem(),
                    StripeWebhookResult.InvalidPayload => Result.Failure(ApiErrors.WebhookPayloadInvalid).ToProblem(),
                    _ => Result.Failure(PaymentGatewayErrors.ProviderUnavailable).ToProblem(),
                };
            })
            .WithName("StripeWebhook")
            .WithTags("Webhooks")
            .AllowAnonymous();
    }
}
