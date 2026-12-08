using CoachDili.Api.Infrastructure;
using CoachDili.Infrastructure.Payments;
using CoachDili.Infrastructure.Payments.Fake;
using Microsoft.Extensions.Options;

namespace CoachDili.Api.Endpoints;

/// <summary>
/// Dev-only checkout page of <see cref="FakePaymentGateway"/> (docs/payments.md §9). Mapped only when
/// <c>Stripe:UseFakeGateway</c> is set, which is rejected in Production. Not part of the OpenAPI document.
/// </summary>
internal sealed class DevFakeCheckoutEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        if (!app.ServiceProvider.GetRequiredService<IOptions<StripeOptions>>().Value.UseFakeGateway)
        {
            return;
        }

        var group = app.MapGroup(FakePaymentGateway.PagePath).AllowAnonymous().ExcludeFromDescription();

        group.MapGet("/", (string sessionId, FakePaymentGateway gateway) =>
            gateway.Find(sessionId) is { } checkout
                ? Results.Content(FakeCheckoutPage.Render(checkout), "text/html; charset=utf-8")
                : Results.NotFound());

        group.MapPost("/pay", async (string sessionId, FakePaymentGateway gateway, CancellationToken cancellationToken) =>
            await gateway.PayAsync(sessionId, cancellationToken) is { } successUrl
                ? Results.Redirect(successUrl.ToString())
                : Results.NotFound());

        group.MapPost("/cancel", (string sessionId, FakePaymentGateway gateway) =>
            gateway.CancelUrl(sessionId) is { } cancelUrl ? Results.Redirect(cancelUrl.ToString()) : Results.NotFound());
    }
}
