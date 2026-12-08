using System.Globalization;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using CoachDili.Domain.Tests.TestUtilities;
using Shouldly;

namespace CoachDili.Domain.Tests.Payments;

public sealed class PaymentTests
{
    private static readonly DateOnly _today = new(2026, 12, 8);
    private static readonly DateTimeOffset _now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private static readonly ClientId _clientId = ClientId.New();

    [Fact]
    public void RecordManual_ValidInput_IsRecordedAndCountsFully()
    {
        var clientPackage = SellTo(new ClientBuilder().Build());

        var payment = Payment.RecordManual(clientPackage.ClientId, clientPackage, 500m, "CHF", PaymentMethod.Cash, _today, "  Cash  ", _today).Value;

        payment.ClientId.ShouldBe(clientPackage.ClientId);
        payment.ClientPackageId.ShouldBe(clientPackage.Id);
        (payment.Amount.Amount, payment.Amount.Currency).ShouldBe((500m, "CHF"));
        payment.Method.ShouldBe(PaymentMethod.Cash);
        payment.PaidAt.ShouldBe(_today);
        payment.RefundedAmount.Amount.ShouldBe(0m);
        payment.Note.ShouldBe("Cash");
        payment.IsVoided.ShouldBeFalse();
        payment.NetAmount.Amount.ShouldBe(500m);
    }

    [Fact]
    public void RecordManual_WithoutClientPackage_IsAllowed() =>
        Payment.RecordManual(_clientId, null, 50m, "CHF", PaymentMethod.Twint, _today, null, _today).Value.ClientPackageId.ShouldBeNull();

    [Theory]
    [InlineData("0")]
    [InlineData("-10")]
    [InlineData("10.001")]
    [InlineData("1000000")]
    public void RecordManual_InvalidAmount_Fails(string amount) =>
        Errors(Payment.RecordManual(_clientId, null, decimal.Parse(amount, CultureInfo.InvariantCulture), "CHF", PaymentMethod.Cash, _today, null, _today), "amount")
            .ShouldBe([PaymentErrors.AmountInvalid]);

    [Theory]
    [InlineData(PaymentMethod.Stripe)]
    [InlineData((PaymentMethod)99)]
    public void RecordManual_StripeOrUndefinedMethod_Fails(PaymentMethod method) =>
        Errors(Payment.RecordManual(_clientId, null, 10m, "CHF", method, _today, null, _today), "method").ShouldBe([PaymentErrors.MethodInvalid]);

    [Theory]
    [InlineData(1)]
    [InlineData(-10000)]
    public void RecordManual_PaidAtInTheFutureOrImplausiblyOld_Fails(int daysFromToday) =>
        Errors(Payment.RecordManual(_clientId, null, 10m, "CHF", PaymentMethod.Cash, _today.AddDays(daysFromToday), null, _today), "paidAt")
            .ShouldBe([PaymentErrors.PaidAtInvalid]);

    [Fact]
    public void RecordManual_NoteTooLong_Fails() =>
        Errors(Payment.RecordManual(_clientId, null, 10m, "CHF", PaymentMethod.Cash, _today, new string('x', 501), _today), "note")
            .ShouldBe([PaymentErrors.NoteTooLong]);

    [Fact]
    public void RecordManual_ClientPackageOfAnotherClient_Throws() =>
        Should.Throw<ArgumentException>(() =>
            Payment.RecordManual(ClientId.New(), SellTo(new ClientBuilder().Build()), 10m, "CHF", PaymentMethod.Cash, _today, null, _today));

    [Fact]
    public void Void_WithReason_MarksThePaymentAndItNoLongerCounts()
    {
        var payment = Record(100m);

        payment.Void("  Wrong amount ", _now).IsSuccess.ShouldBeTrue();

        payment.IsVoided.ShouldBeTrue();
        payment.VoidReason.ShouldBe("Wrong amount");
        payment.VoidedAt.ShouldBe(_now);
        payment.NetAmount.Amount.ShouldBe(0m);
    }

    [Fact]
    public void Void_Twice_Fails()
    {
        var payment = Record(100m);
        payment.Void("Typo", _now);

        payment.Void("Again", _now.AddHours(1)).Error.ShouldBe(PaymentErrors.AlreadyVoided);
        payment.VoidReason.ShouldBe("Typo");
    }

    [Theory]
    [InlineData(null, PaymentErrors.VoidReasonRequired)]
    [InlineData(" ", PaymentErrors.VoidReasonRequired)]
    [InlineData("long", PaymentErrors.VoidReasonTooLong)]
    public void Void_InvalidReason_Fails(string? reason, string code)
    {
        var payment = Record(100m);

        Errors(payment.Void(reason == "long" ? new string('x', 501) : reason, _now), "reason").ShouldBe([code]);
        payment.IsVoided.ShouldBeFalse();
    }

    [Fact]
    public void OutstandingAmount_IsPriceMinusPaidAndMayBeNegative()
    {
        var clientPackage = SellTo(new ClientBuilder().Build());

        clientPackage.OutstandingAmount(Money.Create(400m, "CHF").Value).Amount.ShouldBe(600m);
        clientPackage.OutstandingAmount(Money.Create(1200m, "CHF").Value).Amount.ShouldBe(-200m);
    }

    private static Payment Record(decimal amount) =>
        Payment.RecordManual(_clientId, null, amount, "CHF", PaymentMethod.Cash, _today, null, _today).Value;

    private static ClientPackage SellTo(Client client) =>
        ClientPackage.SellByTrainer(client, new PackageBuilder().Build(), null, null, _now, _today).Value;

    private static string[] Errors(Result result, string field) =>
        result.Error.ShouldBeOfType<ValidationError>().Errors[field];
}
