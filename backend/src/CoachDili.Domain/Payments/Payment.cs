using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;

namespace CoachDili.Domain.Payments;

/// <summary>
/// Money received from a client (docs/domain.md §4.5). Immutable once recorded: corrections of manual payments are
/// made by voiding and recording a new one. Voided payments do not count towards sums.
/// </summary>
public sealed class Payment : AggregateRoot<PaymentId>, IAuditable
{
    public const int NoteMaxLength = 500;
    public const int VoidReasonMaxLength = 500;
    public const decimal MaxAmount = Package.MaxPrice;

    /// <summary>Sanity lower bound for <see cref="PaidAt"/> (catches typos such as 0226).</summary>
    public static readonly DateOnly EarliestPaidAt = new(2000, 1, 1);

    private Payment(PaymentId id)
        : base(id)
    {
    }

    private Payment()
    {
    }

    public ClientId ClientId { get; private set; }

    /// <summary>Optional: a manual payment may be unrelated to a package.</summary>
    public ClientPackageId? ClientPackageId { get; private set; }

    /// <summary>Set for Stripe payments.</summary>
    public OrderId? OrderId { get; private set; }

    /// <summary>Stripe reference (<c>pi_…</c>), used to match refunds. Opaque in the domain.</summary>
    public string? StripePaymentIntentId { get; private set; }

    public Money Amount { get; private set; } = null!;

    public PaymentMethod Method { get; private set; }

    /// <summary>Date of payment (practice time zone), not in the future.</summary>
    public DateOnly PaidAt { get; private set; }

    /// <summary>Only for Stripe payments, mirrored from Stripe refund webhooks.</summary>
    public Money RefundedAmount { get; private set; } = null!;

    public string? Note { get; private set; }

    public bool IsVoided { get; private set; }

    public string? VoidReason { get; private set; }

    public DateTimeOffset? VoidedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    /// <summary>Records money received outside Stripe (cash, bank transfer, on-site TWINT/card, …).</summary>
    /// <param name="clientPackage">Must belong to <paramref name="clientId"/>; null = unrelated to a package.</param>
    /// <param name="currency">The practice currency.</param>
    /// <param name="today">The current date in the practice time zone.</param>
    public static Result<Payment> RecordManual(
        ClientId clientId,
        ClientPackage? clientPackage,
        decimal amount,
        string currency,
        PaymentMethod method,
        DateOnly paidAt,
        string? note,
        DateOnly today)
    {
        if (clientPackage is not null && clientPackage.ClientId != clientId)
        {
            throw new ArgumentException("The client package belongs to another client.", nameof(clientPackage));
        }

        var errors = new FieldErrors();

        var money = Money.Create(amount, currency);
        errors.Require(money.IsSuccess && amount is > 0 and <= MaxAmount, "amount", PaymentErrors.AmountInvalid);
        errors.Require(Enum.IsDefined(method) && method != PaymentMethod.Stripe, "method", PaymentErrors.MethodInvalid);
        errors.Require(paidAt >= EarliestPaidAt && paidAt <= today, "paidAt", PaymentErrors.PaidAtInvalid);

        var trimmedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        errors.Require(trimmedNote is null || trimmedNote.Length <= NoteMaxLength, "note", PaymentErrors.NoteTooLong);

        if (errors.HasErrors)
        {
            return errors.ToError();
        }

        return new Payment(PaymentId.New())
        {
            ClientId = clientId,
            ClientPackageId = clientPackage?.Id,
            Amount = money.Value,
            Method = method,
            PaidAt = paidAt,
            RefundedAmount = Money.Zero(money.Value.Currency),
            Note = trimmedNote,
        };
    }

    /// <summary>Payment of a paid online order (created only by webhook fulfilment).</summary>
    /// <param name="paidAt">The payment date in the practice time zone.</param>
    /// <exception cref="InvalidOperationException">The order is not paid or the package is not the order's.</exception>
    public static Payment RecordStripe(Order order, ClientPackage clientPackage, DateOnly paidAt)
    {
        if (order.Status != OrderStatus.Paid || clientPackage.OrderId != order.Id)
        {
            throw new InvalidOperationException("A Stripe payment needs a paid order and its client package.");
        }

        return new Payment(PaymentId.New())
        {
            ClientId = order.ClientId,
            ClientPackageId = clientPackage.Id,
            OrderId = order.Id,
            StripePaymentIntentId = order.StripePaymentIntentId,
            Amount = order.Amount,
            Method = PaymentMethod.Stripe,
            PaidAt = paidAt,
            RefundedAmount = Money.Zero(order.Amount.Currency),
        };
    }

    /// <summary>
    /// Mirrors a refund made in Stripe. <paramref name="totalRefunded"/> is Stripe's running total, so an older,
    /// smaller total (events out of order) leaves the payment unchanged.
    /// </summary>
    public Result ApplyRefund(Money totalRefunded)
    {
        if (Method != PaymentMethod.Stripe)
        {
            return PaymentErrors.NotAStripePayment;
        }

        if (totalRefunded.Currency != Amount.Currency || totalRefunded.Amount < 0 || totalRefunded.Amount > Amount.Amount)
        {
            return PaymentErrors.RefundInvalid;
        }

        if (totalRefunded.Amount > RefundedAmount.Amount)
        {
            RefundedAmount = totalRefunded;
        }

        return Result.Success();
    }

    /// <summary>The amount that counts towards sums: 0 when voided, otherwise amount minus refunds.</summary>
    public Money NetAmount => IsVoided ? Money.Zero(Amount.Currency) : Amount - RefundedAmount;

    public Result Void(string? reason, DateTimeOffset now)
    {
        if (Method == PaymentMethod.Stripe)
        {
            return PaymentErrors.StripePaymentNotVoidable;
        }

        if (IsVoided)
        {
            return PaymentErrors.AlreadyVoided;
        }

        var trimmed = reason?.Trim() ?? string.Empty;
        var errors = new FieldErrors()
            .Require(trimmed.Length > 0, "reason", PaymentErrors.VoidReasonRequired)
            .Require(trimmed.Length <= VoidReasonMaxLength, "reason", PaymentErrors.VoidReasonTooLong);
        if (errors.HasErrors)
        {
            return errors.ToError();
        }

        IsVoided = true;
        VoidReason = trimmed;
        VoidedAt = now;
        return Result.Success();
    }
}
