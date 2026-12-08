using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Orders.Events;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using CoachDili.Domain.Tests.TestUtilities;
using Shouldly;

namespace CoachDili.Domain.Tests.Orders;

public sealed class OrderTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly _today = new(2026, 12, 8);
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(30);
    private static readonly Money _price = Money.Create(1000m, "CHF").Value;

    [Fact]
    public void BuyProduct_SnapshotsTheProductAndIsPendingUntilTheTimeout()
    {
        var client = new ClientBuilder().Build();
        var package = new PackageBuilder().WithSessions(10).WithDuration(45).WithValidityDays(180).Build();

        var order = Order.BuyProduct(client, package, _now, _timeout).Value;

        (order.ClientId, order.PackageId, order.Purpose, order.Status).ShouldBe((client.Id, package.Id, OrderPurpose.BuyProduct, OrderStatus.Pending));
        (order.Kind, order.ProductName, order.SessionCount, order.SessionDurationMinutes, order.ValidityDays)
            .ShouldBe((PackageKind.Package, "10er-Abo", 10, 45, (int?)180));
        order.Amount.ShouldBe(_price);
        order.ExpiresAt.ShouldBe(_now + _timeout);
        order.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void BuyProduct_ArchivedClient_Fails() =>
        Order.BuyProduct(new ClientBuilder().Archived().Build(), new PackageBuilder().Build(), _now, _timeout).Error.ShouldBe(ClientErrors.Archived);

    [Fact]
    public void BuyProduct_InactiveProduct_Fails() =>
        Order.BuyProduct(new ClientBuilder().Build(), new PackageBuilder().Inactive().Build(), _now, _timeout)
            .Error.ShouldBe(OrderErrors.ProductNotAvailable);

    [Fact]
    public void BuyProduct_ProductNotAvailableOnline_Fails() =>
        Order.BuyProduct(new ClientBuilder().Build(), new PackageBuilder().OnlyForTrainerSale().Build(), _now, _timeout)
            .Error.ShouldBe(OrderErrors.ProductNotAvailable);

    [Fact]
    public void BookAndPay_LinksTheHoldAndExpiresWithIt()
    {
        var client = new ClientBuilder().Build();
        var hold = Appointment.HoldForPayment(client, _now.AddDays(3), 60, _now, _timeout).Value;

        var order = Order.BookAndPay(client, new PackageBuilder().SingleSession().Build(), hold, _now, _timeout).Value;

        (order.Purpose, order.AppointmentId, order.Status).ShouldBe((OrderPurpose.BookAndPay, (AppointmentId?)hold.Id, OrderStatus.Pending));
        order.ExpiresAt.ShouldBe(hold.HoldExpiresAt!.Value);
        order.SessionCount.ShouldBe(1);
    }

    [Fact]
    public void BookAndPay_PackageWithSeveralSessions_Fails()
    {
        var client = new ClientBuilder().Build();
        var hold = Appointment.HoldForPayment(client, _now.AddDays(3), 60, _now, _timeout).Value;

        Order.BookAndPay(client, new PackageBuilder().Build(), hold, _now, _timeout).Error.ShouldBe(OrderErrors.ProductNotAvailable);
    }

    [Fact]
    public void BookAndPay_SingleSessionNotSoldOnline_Fails()
    {
        var client = new ClientBuilder().Build();
        var hold = Appointment.HoldForPayment(client, _now.AddDays(3), 60, _now, _timeout).Value;

        Order.BookAndPay(client, new PackageBuilder().SingleSession().OnlyForTrainerSale().Build(), hold, _now, _timeout)
            .Error.ShouldBe(OrderErrors.ProductNotAvailable);
    }

    [Fact]
    public void MarkPaid_MatchingAmount_IsPaidAndRaisesOrderPaid()
    {
        var order = NewOrder();

        order.MarkPaid("pi_1", _price, _now).IsSuccess.ShouldBeTrue();

        (order.Status, order.PaidAt, order.StripePaymentIntentId).ShouldBe((OrderStatus.Paid, (DateTimeOffset?)_now, "pi_1"));
        order.DomainEvents.ShouldHaveSingleItem().ShouldBe(new OrderPaid(order.Id, order.ClientId));
    }

    [Theory]
    [InlineData("999.99", "CHF")]
    [InlineData("1000", "EUR")]
    [InlineData(null, null)]
    public void MarkPaid_OtherAmount_Fails(string? amount, string? currency)
    {
        var order = NewOrder();
        var paid = amount is null ? null : Money.Create(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), currency!).Value;

        order.MarkPaid("pi_1", paid, _now).Error.ShouldBe(OrderErrors.AmountMismatch);
        order.Status.ShouldBe(OrderStatus.Pending);
    }

    [Fact]
    public void MarkPaid_Twice_Fails()
    {
        var order = NewOrder();
        order.MarkPaid("pi_1", _price, _now);

        order.MarkPaid("pi_1", _price, _now).Error.ShouldBe(OrderErrors.AlreadyPaid);
    }

    [Theory]
    [InlineData(OrderStatus.Expired)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Failed)]
    public void MarkPaid_AfterTheOrderWasClosed_IsStillAccepted(OrderStatus closed)
    {
        var order = NewOrder();
        Close(order, closed);

        order.MarkPaid("pi_1", _price, _now).IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Paid);
    }

    [Theory]
    [InlineData(OrderStatus.Expired)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Failed)]
    public void Close_Pending_SetsTheStatusOnce(OrderStatus closed)
    {
        var order = NewOrder();

        Close(order, closed).IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(closed);
        Close(order, closed).Error.ShouldBe(OrderErrors.NotPending);
    }

    [Fact]
    public void Close_Paid_Fails()
    {
        var order = NewOrder();
        order.MarkPaid("pi_1", _price, _now);

        order.Cancel().Error.ShouldBe(OrderErrors.NotPending);
        order.Status.ShouldBe(OrderStatus.Paid);
    }

    [Fact]
    public void CreateFromOrder_UsesTheOrderSnapshotAndStartsOnThePaymentDate()
    {
        var order = NewOrder(validityDays: 90);
        order.MarkPaid("pi_1", _price, _now);

        var clientPackage = ClientPackage.CreateFromOrder(order, _now, _today);

        (clientPackage.ClientId, clientPackage.PackageId, clientPackage.OrderId).ShouldBe((order.ClientId, order.PackageId, (OrderId?)order.Id));
        (clientPackage.Source, clientPackage.Name, clientPackage.SessionCount, clientPackage.Price).ShouldBe((ClientPackageSource.OnlinePurchase, "10er-Abo", 10, _price));
        (clientPackage.SoldAt, clientPackage.ValidFrom, clientPackage.ValidUntil).ShouldBe((_now, _today, (DateOnly?)_today.AddDays(90)));
    }

    [Fact]
    public void CreateFromOrder_UnpaidOrder_Throws() =>
        Should.Throw<InvalidOperationException>(() => ClientPackage.CreateFromOrder(NewOrder(), _now, _today));

    [Fact]
    public void RecordStripe_PaysTheClientPackageFully()
    {
        var order = NewOrder();
        order.MarkPaid("pi_1", _price, _now);
        var clientPackage = ClientPackage.CreateFromOrder(order, _now, _today);

        var payment = Payment.RecordStripe(order, clientPackage, _today);

        (payment.Method, payment.ClientId, payment.ClientPackageId, payment.OrderId, payment.StripePaymentIntentId)
            .ShouldBe((PaymentMethod.Stripe, order.ClientId, (ClientPackageId?)clientPackage.Id, (OrderId?)order.Id, "pi_1"));
        (payment.Amount, payment.PaidAt, payment.RefundedAmount.Amount).ShouldBe((_price, _today, 0m));
        clientPackage.OutstandingAmount(payment.NetAmount).Amount.ShouldBe(0m);
        payment.Void("Mistake", _now).Error.ShouldBe(PaymentErrors.StripePaymentNotVoidable);
    }

    [Fact]
    public void ApplyRefund_KeepsTheLargestTotalAndReducesTheNetAmount()
    {
        var payment = PaidStripePayment();

        payment.ApplyRefund(Money.Create(300m, "CHF").Value).IsSuccess.ShouldBeTrue();
        payment.ApplyRefund(Money.Create(100m, "CHF").Value).IsSuccess.ShouldBeTrue();

        payment.RefundedAmount.Amount.ShouldBe(300m);
        payment.NetAmount.Amount.ShouldBe(700m);
    }

    [Theory]
    [InlineData("1000.01", "CHF")]
    [InlineData("10", "EUR")]
    public void ApplyRefund_InvalidAmount_Fails(string amount, string currency) =>
        PaidStripePayment().ApplyRefund(Money.Create(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), currency).Value)
            .Error.ShouldBe(PaymentErrors.RefundInvalid);

    [Fact]
    public void ApplyRefund_ManualPayment_Fails() =>
        Payment.RecordManual(ClientId.New(), null, 10m, "CHF", PaymentMethod.Cash, _today, null, _today).Value
            .ApplyRefund(Money.Create(1m, "CHF").Value).Error.ShouldBe(PaymentErrors.NotAStripePayment);

    private static Order NewOrder(int? validityDays = 180) =>
        Order.BuyProduct(new ClientBuilder().Build(), new PackageBuilder().WithValidityDays(validityDays).Build(), _now, _timeout).Value;

    private static Payment PaidStripePayment()
    {
        var order = NewOrder();
        order.MarkPaid("pi_1", _price, _now);
        return Payment.RecordStripe(order, ClientPackage.CreateFromOrder(order, _now, _today), _today);
    }

    private static CoachDili.Domain.Abstractions.Result Close(Order order, OrderStatus status) => status switch
    {
        OrderStatus.Expired => order.Expire(),
        OrderStatus.Cancelled => order.Cancel(),
        _ => order.Fail(),
    };
}
