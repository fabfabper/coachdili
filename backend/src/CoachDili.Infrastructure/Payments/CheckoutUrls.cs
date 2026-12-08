using CoachDili.Infrastructure.Email;

namespace CoachDili.Infrastructure.Payments;

/// <summary>SPA pages the provider redirects to after checkout (docs/payments.md §3).</summary>
internal static class CheckoutUrls
{
    public static Uri Success(AppOptions app, Guid orderId) => app.BuildUrl($"/checkout/success?orderId={orderId}");

    public static Uri Cancelled(AppOptions app, Guid orderId) => app.BuildUrl($"/checkout/cancelled?orderId={orderId}");
}
