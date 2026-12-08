using CoachDili.Domain.Common;

namespace CoachDili.Infrastructure.Payments;

/// <summary>Conversion between <see cref="Money"/> and Stripe's integer minor units (CHF 120.00 → 12000).</summary>
internal static class StripeAmounts
{
    // The practice currencies (docs/settings.md); all have two decimal places at Stripe.
    private static readonly HashSet<string> _twoDecimalCurrencies = new(StringComparer.OrdinalIgnoreCase) { "CHF", "EUR", "USD", "GBP" };

    /// <exception cref="ArgumentException">The currency is not supported.</exception>
    public static long ToMinorUnits(Money money)
    {
        if (!_twoDecimalCurrencies.Contains(money.Currency))
        {
            throw new ArgumentException($"Currency '{money.Currency}' is not supported.", nameof(money));
        }

        return decimal.ToInt64(money.Amount * 100m);
    }

    /// <summary>Null if <paramref name="minorUnits"/> is missing or the currency is not supported.</summary>
    public static Money? FromMinorUnits(long? minorUnits, string? currency)
    {
        if (minorUnits is not { } units || currency is null || !_twoDecimalCurrencies.Contains(currency))
        {
            return null;
        }

        var money = Money.Create(units / 100m, currency);
        return money.IsSuccess ? money.Value : null;
    }
}
