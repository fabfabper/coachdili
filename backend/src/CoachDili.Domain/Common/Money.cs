using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Common;

/// <summary>
/// An amount in an ISO 4217 currency. Amounts may be zero or negative (e.g. outstanding amounts after
/// an overpayment); aggregates enforce their own sign rules such as "price &gt; 0".
/// </summary>
public sealed record Money
{
    private const int _maxDecimalPlaces = 2;

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public string Currency { get; }

    public static Result<Money> Create(decimal amount, string currency)
    {
        var normalizedCurrency = currency?.Trim().ToUpperInvariant() ?? string.Empty;

        if (normalizedCurrency.Length != 3 || !normalizedCurrency.All(char.IsAsciiLetterUpper))
        {
            return MoneyErrors.InvalidCurrency;
        }

        if (amount != decimal.Round(amount, _maxDecimalPlaces))
        {
            return MoneyErrors.TooManyDecimalPlaces;
        }

        return new Money(amount, normalizedCurrency);
    }

    /// <exception cref="ArgumentException">The currency is not a valid ISO 4217 code.</exception>
    public static Money Zero(string currency)
    {
        var result = Create(0m, currency);
        return result.IsSuccess ? result.Value : throw new ArgumentException(result.Error.Description, nameof(currency));
    }

    public static Money operator +(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return new Money(left.Amount + right.Amount, left.Currency);
    }

    public static Money operator -(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return new Money(left.Amount - right.Amount, left.Currency);
    }

    private static void EnsureSameCurrency(Money left, Money right)
    {
        if (left.Currency != right.Currency)
        {
            throw new InvalidOperationException($"Cannot combine amounts in {left.Currency} and {right.Currency}.");
        }
    }
}
