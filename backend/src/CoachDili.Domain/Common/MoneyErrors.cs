using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Common;

public static class MoneyErrors
{
    public static readonly Error InvalidCurrency =
        Error.Validation("Money.InvalidCurrency", "The currency must be a three-letter ISO 4217 code.");

    public static readonly Error TooManyDecimalPlaces =
        Error.Validation("Money.TooManyDecimalPlaces", "The amount must not have more than two decimal places.");
}
