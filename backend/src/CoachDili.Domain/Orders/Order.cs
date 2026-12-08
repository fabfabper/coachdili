using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Domain.Orders.Events;
using CoachDili.Domain.Packages;

namespace CoachDili.Domain.Orders;

/// <summary>
/// An online purchase by a client, paid through one Stripe Checkout session (docs/domain.md §4.4). The product is
/// snapshotted when ordering, so fulfilment does not depend on later product changes.
/// </summary>
public sealed class Order : AggregateRoot<OrderId>, IAuditable
{
    public const int StripeIdMaxLength = 255;

    private Order(OrderId id)
        : base(id)
    {
    }

    private Order()
    {
    }

    public ClientId ClientId { get; private set; }

    public PackageId PackageId { get; private set; }

    public OrderPurpose Purpose { get; private set; }

    /// <summary>For <see cref="OrderPurpose.BookAndPay"/>: the appointment holding the slot while the client pays.</summary>
    public AppointmentId? AppointmentId { get; private set; }

    public PackageKind Kind { get; private set; }

    public string ProductName { get; private set; } = null!;

    public int SessionCount { get; private set; }

    public int SessionDurationMinutes { get; private set; }

    public int? ValidityDays { get; private set; }

    /// <summary>Snapshot of the product price; the only amount that is charged and accepted.</summary>
    public Money Amount { get; private set; } = null!;

    public OrderStatus Status { get; private set; }

    /// <summary>Also the expiry of the checkout session at the provider.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    public string? StripeCheckoutSessionId { get; private set; }

    public string? StripePaymentIntentId { get; private set; }

    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c> concurrency token.</summary>
    public uint Version { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    public bool IsPending => Status == OrderStatus.Pending;

    /// <summary>A client buys a package or single session to use later.</summary>
    /// <param name="checkoutTimeout"><c>Payments.CheckoutTimeoutMinutes</c>.</param>
    public static Result<Order> BuyProduct(Client client, Package package, DateTimeOffset now, TimeSpan checkoutTimeout)
    {
        if (client.IsArchived)
        {
            return ClientErrors.Archived;
        }

        if (!package.IsActive || !package.IsAvailableOnline)
        {
            return OrderErrors.ProductNotAvailable;
        }

        return new Order(OrderId.New())
        {
            ClientId = client.Id,
            PackageId = package.Id,
            Purpose = OrderPurpose.BuyProduct,
            Kind = package.Kind,
            ProductName = package.Name,
            SessionCount = package.SessionCount,
            SessionDurationMinutes = package.SessionDurationMinutes,
            ValidityDays = package.ValidityDays,
            Amount = package.Price,
            Status = OrderStatus.Pending,
            ExpiresAt = now + checkoutTimeout,
        };
    }

    /// <summary>
    /// A client pays a single session for a specific slot (book &amp; pay). The <paramref name="hold"/> must have been
    /// created with the same <paramref name="now"/> and <paramref name="checkoutTimeout"/>, so both expire together.
    /// </summary>
    public static Result<Order> BookAndPay(Client client, Package package, Appointment hold, DateTimeOffset now, TimeSpan checkoutTimeout)
    {
        if (package.Kind != PackageKind.SingleSession)
        {
            return OrderErrors.ProductNotAvailable;
        }

        if (hold.Status != AppointmentStatus.PendingPayment || hold.ClientId != client.Id)
        {
            throw new ArgumentException("The hold must be a pending payment appointment of the client.", nameof(hold));
        }

        var created = BuyProduct(client, package, now, checkoutTimeout);
        if (created.IsFailure)
        {
            return created;
        }

        var order = created.Value;
        order.Purpose = OrderPurpose.BookAndPay;
        order.AppointmentId = hold.Id;
        return order;
    }

    public void AttachCheckoutSession(string sessionId)
    {
        if (StripeCheckoutSessionId is not null && StripeCheckoutSessionId != sessionId)
        {
            throw new InvalidOperationException("The order already has another checkout session.");
        }

        StripeCheckoutSessionId = sessionId;
    }

    /// <summary>
    /// The provider confirmed the payment. Also accepted after the order expired, was cancelled or failed: the money
    /// has arrived, so the client gets what they paid for.
    /// </summary>
    /// <param name="amountPaid">As confirmed by the provider; must equal <see cref="Amount"/>.</param>
    public Result MarkPaid(string? paymentIntentId, Money? amountPaid, DateTimeOffset now)
    {
        if (Status == OrderStatus.Paid)
        {
            return OrderErrors.AlreadyPaid;
        }

        if (amountPaid != Amount)
        {
            return OrderErrors.AmountMismatch;
        }

        Status = OrderStatus.Paid;
        PaidAt = now;
        StripePaymentIntentId = paymentIntentId;
        Raise(new OrderPaid(Id, ClientId));
        return Result.Success();
    }

    /// <summary>Book &amp; pay paid too late: the held slot is taken, so the client keeps the credit and rebooks.</summary>
    public void ReportSlotUnavailable()
    {
        if (Purpose != OrderPurpose.BookAndPay || Status != OrderStatus.Paid || AppointmentId is not { } appointmentId)
        {
            throw new InvalidOperationException("Only a paid book & pay order can lose its slot.");
        }

        Raise(new BookAndPaySlotUnavailable(Id, appointmentId));
    }

    /// <summary>The checkout session expired without payment.</summary>
    public Result Expire() => ClosePending(OrderStatus.Expired);

    /// <summary>The client left the checkout.</summary>
    public Result Cancel() => ClosePending(OrderStatus.Cancelled);

    /// <summary>An asynchronous payment failed.</summary>
    public Result Fail() => ClosePending(OrderStatus.Failed);

    private Result ClosePending(OrderStatus status)
    {
        if (!IsPending)
        {
            return OrderErrors.NotPending;
        }

        Status = status;
        return Result.Success();
    }
}
