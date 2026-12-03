using CoachDili.Domain.Common;
using Shouldly;

namespace CoachDili.Domain.Tests.Common;

public sealed class MoneyTests
{
    [Theory]
    [InlineData(120, "CHF")]
    [InlineData(0, "EUR")]
    [InlineData(-15.5, "CHF")]
    [InlineData(99.95, "CHF")]
    public void Create_ValidInput_Succeeds(decimal amount, string currency)
    {
        var result = Money.Create(amount, currency);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Amount.ShouldBe(amount);
        result.Value.Currency.ShouldBe(currency);
    }

    [Fact]
    public void Create_LowerCaseCurrencyWithWhitespace_NormalizesCurrency()
    {
        var result = Money.Create(10m, " chf ");

        result.Value.Currency.ShouldBe("CHF");
    }

    [Theory]
    [InlineData("")]
    [InlineData("CH")]
    [InlineData("CHFX")]
    [InlineData("C1F")]
    [InlineData("ÄBC")]
    [InlineData(null)]
    public void Create_InvalidCurrency_FailsWithInvalidCurrency(string? currency)
    {
        var result = Money.Create(10m, currency!);

        result.Error.ShouldBe(MoneyErrors.InvalidCurrency);
    }

    [Fact]
    public void Create_MoreThanTwoDecimalPlaces_FailsWithTooManyDecimalPlaces()
    {
        var result = Money.Create(10.005m, "CHF");

        result.Error.ShouldBe(MoneyErrors.TooManyDecimalPlaces);
    }

    [Fact]
    public void Create_TrailingZerosBeyondTwoDecimalPlaces_Succeeds()
    {
        Money.Create(10.000m, "CHF").IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Equals_SameValueWithDifferentScale_AreEqual()
    {
        Money.Create(10m, "CHF").Value.ShouldBe(Money.Create(10.00m, "CHF").Value);
    }

    [Fact]
    public void Equals_DifferentCurrency_AreNotEqual()
    {
        Money.Create(10m, "CHF").Value.ShouldNotBe(Money.Create(10m, "EUR").Value);
    }

    [Fact]
    public void Add_SameCurrency_SumsAmounts()
    {
        var sum = Chf(100m) + Chf(20.50m);

        sum.ShouldBe(Chf(120.50m));
    }

    [Fact]
    public void Subtract_ResultBelowZero_ReturnsNegativeAmount()
    {
        var difference = Chf(100m) - Chf(120m);

        difference.ShouldBe(Chf(-20m));
    }

    [Fact]
    public void Add_DifferentCurrencies_Throws()
    {
        Should.Throw<InvalidOperationException>(() => Chf(1m) + Money.Create(1m, "EUR").Value);
    }

    [Fact]
    public void Subtract_DifferentCurrencies_Throws()
    {
        Should.Throw<InvalidOperationException>(() => Chf(1m) - Money.Create(1m, "EUR").Value);
    }

    [Fact]
    public void Zero_ValidCurrency_ReturnsZeroAmount()
    {
        Money.Zero("chf").ShouldBe(Chf(0m));
    }

    [Fact]
    public void Zero_InvalidCurrency_Throws()
    {
        Should.Throw<ArgumentException>(() => Money.Zero("XX"));
    }

    private static Money Chf(decimal amount) => Money.Create(amount, "CHF").Value;
}
