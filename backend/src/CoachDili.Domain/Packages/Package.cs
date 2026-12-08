using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Common;

namespace CoachDili.Domain.Packages;

/// <summary>
/// A product the trainer sells: a package of several sessions or a single session (docs/domain.md §4.2).
/// Products are deactivated, never deleted; ClientPackages keep a snapshot, so changes do not affect them.
/// </summary>
public sealed class Package : AggregateRoot<PackageId>, IAuditable
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 1000;
    public const int MinPackageSessionCount = 2;
    public const int MaxPackageSessionCount = 100;
    public const int MinSessionDurationMinutes = 15;
    public const int MaxSessionDurationMinutes = 240;
    public const int SessionDurationStepMinutes = 15;
    public const int MaxValidityDays = 3650;
    public const int MaxSortOrder = 9999;

    /// <summary>The largest amount a Stripe Checkout Session accepts (in the currencies the practice can use).</summary>
    public const decimal MaxPrice = 999_999.99m;

    private Package(PackageId id)
        : base(id)
    {
    }

    private Package()
    {
    }

    public PackageKind Kind { get; private set; }

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public int SessionCount { get; private set; }

    public int SessionDurationMinutes { get; private set; }

    public Money Price { get; private set; } = null!;

    /// <summary>Null = ClientPackages of this product never expire.</summary>
    public int? ValidityDays { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Clients can buy it themselves (Stripe). Otherwise only the trainer can sell it.</summary>
    public bool IsAvailableOnline { get; private set; }

    /// <summary>Display order in the shop and the trainer's product list (ascending).</summary>
    public int SortOrder { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    /// <param name="sessionCount">Must be 1 for <see cref="PackageKind.SingleSession"/>.</param>
    /// <param name="currency">The practice currency (<c>Practice.Currency</c>).</param>
    public static Result<Package> Create(
        PackageKind kind,
        string? name,
        string? description,
        int sessionCount,
        int sessionDurationMinutes,
        decimal price,
        string currency,
        int? validityDays,
        bool isAvailableOnline,
        int sortOrder)
    {
        var errors = new FieldErrors();
        errors.Require(Enum.IsDefined(kind), "kind", PackageErrors.KindInvalid);

        var details = Details.Create(kind, name, description, sessionCount, sessionDurationMinutes, price, currency, validityDays, sortOrder);
        if (errors.HasErrors || details.IsFailure)
        {
            return errors.Merge(details).ToError();
        }

        var package = new Package(PackageId.New())
        {
            Kind = kind,
            IsActive = true,
        };
        package.Apply(details.Value, isAvailableOnline);
        return package;
    }

    /// <summary>Trainer edit. <see cref="Kind"/> cannot be changed.</summary>
    public Result Update(
        string? name,
        string? description,
        int sessionCount,
        int sessionDurationMinutes,
        decimal price,
        string currency,
        int? validityDays,
        bool isAvailableOnline,
        int sortOrder)
    {
        var details = Details.Create(Kind, name, description, sessionCount, sessionDurationMinutes, price, currency, validityDays, sortOrder);
        if (details.IsFailure)
        {
            return details.Error;
        }

        Apply(details.Value, isAvailableOnline);
        return Result.Success();
    }

    public Result Activate()
    {
        if (IsActive)
        {
            return PackageErrors.AlreadyActive;
        }

        IsActive = true;
        return Result.Success();
    }

    /// <summary>Inactive products cannot be sold; existing ClientPackages are unaffected.</summary>
    public Result Deactivate()
    {
        if (!IsActive)
        {
            return PackageErrors.AlreadyInactive;
        }

        IsActive = false;
        return Result.Success();
    }

    private void Apply(Details details, bool isAvailableOnline)
    {
        Name = details.Name;
        Description = details.Description;
        SessionCount = details.SessionCount;
        SessionDurationMinutes = details.SessionDurationMinutes;
        Price = details.Price;
        ValidityDays = details.ValidityDays;
        SortOrder = details.SortOrder;
        IsAvailableOnline = isAvailableOnline;
    }

    private sealed record Details(
        string Name,
        string? Description,
        int SessionCount,
        int SessionDurationMinutes,
        Money Price,
        int? ValidityDays,
        int SortOrder)
    {
        public static Result<Details> Create(
            PackageKind kind,
            string? name,
            string? description,
            int sessionCount,
            int sessionDurationMinutes,
            decimal price,
            string currency,
            int? validityDays,
            int sortOrder)
        {
            var errors = new FieldErrors();

            var trimmedName = name?.Trim() ?? string.Empty;
            errors.Require(trimmedName.Length > 0, "name", PackageErrors.NameRequired)
                .Require(trimmedName.Length <= NameMaxLength, "name", PackageErrors.NameTooLong);

            var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            errors.Require(
                trimmedDescription is null || trimmedDescription.Length <= DescriptionMaxLength,
                "description",
                PackageErrors.DescriptionTooLong);

            var validSessionCount = kind == PackageKind.SingleSession
                ? sessionCount == 1
                : sessionCount is >= MinPackageSessionCount and <= MaxPackageSessionCount;
            errors.Require(validSessionCount, "sessionCount", PackageErrors.SessionCountInvalid);

            errors.Require(
                sessionDurationMinutes is >= MinSessionDurationMinutes and <= MaxSessionDurationMinutes
                    && sessionDurationMinutes % SessionDurationStepMinutes == 0,
                "sessionDurationMinutes",
                PackageErrors.SessionDurationInvalid);

            var money = Money.Create(price, currency);
            errors.Require(money.IsSuccess && price is > 0 and <= MaxPrice, "price", PackageErrors.PriceInvalid);

            errors.Require(validityDays is null or (>= 1 and <= MaxValidityDays), "validityDays", PackageErrors.ValidityDaysInvalid);
            errors.Require(sortOrder is >= 0 and <= MaxSortOrder, "sortOrder", PackageErrors.SortOrderInvalid);

            return errors.HasErrors
                ? errors.ToError()
                : new Details(trimmedName, trimmedDescription, sessionCount, sessionDurationMinutes, money.Value, validityDays, sortOrder);
        }
    }
}
