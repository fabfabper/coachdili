using CoachDili.Api.IntegrationTests.TestUtilities.Payments;
using CoachDili.Application.Abstractions.Payments;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Payments;
using Shouldly;
using Stripe;

namespace CoachDili.Api.IntegrationTests.Payments.Stripe;

public sealed class StripeEventMapperTests
{
    private static readonly Guid _orderId = Guid.NewGuid();
    private static readonly Money _chf120 = Money.Create(120m, "CHF").Value;

    [Theory]
    [InlineData(EventTypes.CheckoutSessionCompleted)]
    [InlineData(EventTypes.CheckoutSessionAsyncPaymentSucceeded)]
    public void Map_PaidSession_IsCheckoutSessionPaid(string type) =>
        Map(StripeTestEvents.CheckoutSession(type, _orderId, eventId: "evt_1"))
            .ShouldBe(new CheckoutSessionPaid("evt_1", "cs_test_1", _orderId, "pi_test_1", _chf120));

    [Fact]
    public void Map_CompletedButUnpaidSession_RequiresNoAction() =>
        Map(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, _orderId, paymentStatus: "unpaid")).ShouldBeNull();

    [Fact]
    public void Map_ExpiredSession_IsCheckoutSessionExpired() =>
        Map(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionExpired, _orderId, paymentStatus: "unpaid", eventId: "evt_1"))
            .ShouldBe(new CheckoutSessionExpired("evt_1", "cs_test_1", _orderId));

    [Fact]
    public void Map_AsyncPaymentFailed_IsCheckoutSessionPaymentFailed() =>
        Map(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionAsyncPaymentFailed, _orderId, paymentStatus: "unpaid", eventId: "evt_1"))
            .ShouldBe(new CheckoutSessionPaymentFailed("evt_1", "cs_test_1", _orderId));

    [Fact]
    public void Map_ChargeRefunded_CarriesTheTotalRefundedAmount() =>
        Map(StripeTestEvents.ChargeRefunded(5050, eventId: "evt_1"))
            .ShouldBe(new ChargeRefunded("evt_1", "pi_test_1", Money.Create(50.50m, "CHF").Value));

    [Fact]
    public void Map_OrderIdOnlyInMetadata_IsUsed()
    {
        var payload = StripeTestEvents.Event(EventTypes.CheckoutSessionExpired, new System.Text.Json.Nodes.JsonObject
        {
            ["id"] = "cs_test_1",
            ["object"] = "checkout.session",
            ["metadata"] = new System.Text.Json.Nodes.JsonObject { ["orderId"] = _orderId.ToString() },
        });

        Map(payload).ShouldBeOfType<CheckoutSessionExpired>().OrderId.ShouldBe(_orderId);
    }

    [Fact]
    public void Map_UnsupportedCurrency_HasNoAmount() =>
        Map(StripeTestEvents.CheckoutSession(EventTypes.CheckoutSessionCompleted, _orderId, currency: "jpy"))
            .ShouldBeOfType<CheckoutSessionPaid>().AmountTotal.ShouldBeNull();

    [Fact]
    public void Map_OtherEventType_RequiresNoAction() =>
        Map(StripeTestEvents.Event("customer.created", new System.Text.Json.Nodes.JsonObject { ["id"] = "cus_1", ["object"] = "customer" }))
            .ShouldBeNull();

    [Theory]
    [InlineData("120.00", 12000)]
    [InlineData("0.05", 5)]
    [InlineData("999999.99", 99999999)]
    public void StripeAmounts_ConvertBetweenMoneyAndMinorUnits(string amount, long minorUnits)
    {
        var money = Money.Create(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), "EUR").Value;

        StripeAmounts.ToMinorUnits(money).ShouldBe(minorUnits);
        StripeAmounts.FromMinorUnits(minorUnits, "eur").ShouldBe(money);
    }

    [Fact]
    public void StripeAmounts_UnsupportedCurrency_IsRejected()
    {
        Should.Throw<ArgumentException>(() => StripeAmounts.ToMinorUnits(Money.Create(1m, "JPY").Value));
        StripeAmounts.FromMinorUnits(100, "jpy").ShouldBeNull();
        StripeAmounts.FromMinorUnits(null, "chf").ShouldBeNull();
    }

    private static PaymentEvent? Map(string payload) =>
        StripeEventMapper.Map(EventUtility.ParseEvent(payload, throwOnApiVersionMismatch: false));
}
