using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Domain.Orders;

namespace CoachDili.Domain.Packages;

/// <summary>
/// A product sold to a client, with credits and validity (docs/domain.md §4.3). Product fields are snapshotted,
/// so later product changes do not affect it. Validity dates are calendar dates in the practice time zone (inclusive).
/// </summary>
public sealed class ClientPackage : AggregateRoot<ClientPackageId>, IAuditable
{
    private ClientPackage(ClientPackageId id)
        : base(id)
    {
    }

    private ClientPackage()
    {
    }

    public ClientId ClientId { get; private set; }

    public PackageId PackageId { get; private set; }

    public PackageKind Kind { get; private set; }

    public string Name { get; private set; } = null!;

    public int SessionCount { get; private set; }

    public int SessionDurationMinutes { get; private set; }

    /// <summary>The product price at sale time, or the trainer's override (discount).</summary>
    public Money Price { get; private set; } = null!;

    public ClientPackageSource Source { get; private set; }

    /// <summary>Set when <see cref="Source"/> is <see cref="ClientPackageSource.OnlinePurchase"/>.</summary>
    public OrderId? OrderId { get; private set; }

    public DateTimeOffset SoldAt { get; private set; }

    public DateOnly ValidFrom { get; private set; }

    /// <summary>Inclusive; null = never expires.</summary>
    public DateOnly? ValidUntil { get; private set; }

    /// <summary>
    /// Credits reserved or used by linked appointments (Scheduled, Completed, LateCancelled, NoShow). Changed only
    /// through <see cref="ReserveCredit"/>/<see cref="ReleaseCredit"/>; <see cref="Version"/> prevents double spending.
    /// </summary>
    public int UsedCredits { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c> concurrency token.</summary>
    public uint Version { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    public int RemainingCredits => Math.Max(0, SessionCount - UsedCredits);

    public bool IsCancelled => CancelledAt is not null;

    /// <summary><c>Price − paid</c>; negative = overpaid (allowed, shown as a warning).</summary>
    /// <param name="paid">Sum of the net amounts of the non-voided payments linked to this package.</param>
    public Money OutstandingAmount(Money paid) => Price - paid;

    /// <summary>Trainer sale (payment is recorded separately, so the package may have an outstanding amount).</summary>
    /// <param name="price">Override of the product price (discount, 0 allowed); null = the product price.</param>
    /// <param name="validFrom">Start of validity; null = <paramref name="today"/>.</param>
    /// <param name="today">The current date in the practice time zone.</param>
    public static Result<ClientPackage> SellByTrainer(
        Client client,
        Package package,
        decimal? price,
        DateOnly? validFrom,
        DateTimeOffset now,
        DateOnly today)
    {
        if (client.IsArchived)
        {
            return ClientErrors.Archived;
        }

        if (!package.IsActive)
        {
            return PackageErrors.Inactive;
        }

        var salePrice = package.Price;
        if (price is { } amount)
        {
            var money = Money.Create(amount, package.Price.Currency);
            if (money.IsFailure || amount is < 0 or > Package.MaxPrice)
            {
                return new FieldErrors().Add("price", ClientPackageErrors.PriceInvalid).ToError();
            }

            salePrice = money.Value;
        }

        var from = validFrom ?? today;
        return new ClientPackage(ClientPackageId.New())
        {
            ClientId = client.Id,
            PackageId = package.Id,
            Kind = package.Kind,
            Name = package.Name,
            SessionCount = package.SessionCount,
            SessionDurationMinutes = package.SessionDurationMinutes,
            Price = salePrice,
            Source = ClientPackageSource.TrainerSale,
            SoldAt = now,
            ValidFrom = from,
            ValidUntil = package.ValidityDays is { } days ? from.AddDays(days) : null,
        };
    }

    /// <summary>Online purchase: created from a paid order's snapshot; fully paid by its Stripe payment.</summary>
    /// <param name="today">The payment date in the practice time zone (start of validity).</param>
    /// <exception cref="InvalidOperationException">The order is not paid.</exception>
    public static ClientPackage CreateFromOrder(Order order, DateTimeOffset now, DateOnly today)
    {
        if (order.Status != OrderStatus.Paid)
        {
            throw new InvalidOperationException("Only paid orders create a client package.");
        }

        return new ClientPackage(ClientPackageId.New())
        {
            ClientId = order.ClientId,
            PackageId = order.PackageId,
            Kind = order.Kind,
            Name = order.ProductName,
            SessionCount = order.SessionCount,
            SessionDurationMinutes = order.SessionDurationMinutes,
            Price = order.Amount,
            Source = ClientPackageSource.OnlinePurchase,
            OrderId = order.Id,
            SoldAt = now,
            ValidFrom = today,
            ValidUntil = order.ValidityDays is { } days ? today.AddDays(days) : null,
        };
    }

    public ClientPackageStatus GetStatus(DateOnly today)
    {
        if (IsCancelled)
        {
            return ClientPackageStatus.Cancelled;
        }

        if (RemainingCredits == 0)
        {
            return ClientPackageStatus.Exhausted;
        }

        return ValidUntil < today ? ClientPackageStatus.Expired : ClientPackageStatus.Active;
    }

    public bool IsValidOn(DateOnly date) => date >= ValidFrom && (ValidUntil is null || date <= ValidUntil);

    /// <summary>Whether one credit can be used for an appointment starting on <paramref name="startDate"/> (practice time zone).</summary>
    public Result CanCover(DateOnly startDate, int durationMinutes)
    {
        if (IsCancelled)
        {
            return ClientPackageErrors.Cancelled;
        }

        if (RemainingCredits < 1)
        {
            return ClientPackageErrors.NoCreditsLeft;
        }

        if (!IsValidOn(startDate))
        {
            return ClientPackageErrors.NotValidOnDate;
        }

        return durationMinutes == SessionDurationMinutes ? Result.Success() : ClientPackageErrors.DurationMismatch;
    }

    /// <summary>Reserves a credit for a scheduled appointment.</summary>
    public Result ReserveCredit(DateOnly startDate, int durationMinutes)
    {
        var allowed = CanCover(startDate, durationMinutes);
        if (allowed.IsSuccess)
        {
            UsedCredits++;
        }

        return allowed;
    }

    /// <summary>Gives a credit back (appointment cancelled in time).</summary>
    public Result ReleaseCredit()
    {
        if (UsedCredits == 0)
        {
            return ClientPackageErrors.NoCreditsUsed;
        }

        UsedCredits--;
        return Result.Success();
    }

    /// <summary>Moves <see cref="ValidUntil"/> to a later date (also re-opens an expired package).</summary>
    public Result Extend(DateOnly validUntil)
    {
        if (IsCancelled)
        {
            return ClientPackageErrors.Cancelled;
        }

        if (ValidUntil is not { } current)
        {
            return ClientPackageErrors.NoExpiry;
        }

        if (validUntil <= current)
        {
            return new FieldErrors().Add("validUntil", ClientPackageErrors.ValidUntilNotLater).ToError();
        }

        ValidUntil = validUntil;
        return Result.Success();
    }

    /// <param name="hasFutureScheduledAppointments">Whether linked appointments in the future are still scheduled.</param>
    public Result Cancel(bool hasFutureScheduledAppointments, DateTimeOffset now)
    {
        if (IsCancelled)
        {
            return ClientPackageErrors.AlreadyCancelled;
        }

        if (hasFutureScheduledAppointments)
        {
            return ClientPackageErrors.HasFutureAppointments;
        }

        CancelledAt = now;
        return Result.Success();
    }
}
