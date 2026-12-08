using System.Globalization;
using System.Net;

namespace CoachDili.Infrastructure.Payments.Fake;

/// <summary>Minimal HTML for the dev-only fake checkout (a developer tool, so not translated).</summary>
public static class FakeCheckoutPage
{
    public static string Render(FakeCheckout checkout)
    {
        var sessionId = WebUtility.UrlEncode(checkout.SessionId);
        var product = WebUtility.HtmlEncode(checkout.Request.ProductName);
        var amount = string.Create(CultureInfo.InvariantCulture, $"{checkout.Request.Amount.Currency} {checkout.Request.Amount.Amount:0.00}");
        var actions = checkout.Status == FakeCheckoutStatus.Open
            ? $"""
              <form method="post" action="{FakePaymentGateway.PagePath}/pay?sessionId={sessionId}"><button type="submit">Pay</button></form>
              <form method="post" action="{FakePaymentGateway.PagePath}/cancel?sessionId={sessionId}"><button type="submit">Cancel</button></form>
              """
            : $"<p>This session is {checkout.Status.ToString().ToLowerInvariant()}.</p>";

        return $"""
            <!doctype html>
            <html lang="en">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Fake checkout</title></head>
            <body>
            <h1>Fake checkout (development)</h1>
            <p>{product}: <strong>{amount}</strong></p>
            {actions}
            </body>
            </html>
            """;
    }
}
