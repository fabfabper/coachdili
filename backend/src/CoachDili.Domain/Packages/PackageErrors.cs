using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Packages;

public static class PackageErrors
{
    public const string KindInvalid = "Packages.KindInvalid";
    public const string NameRequired = "Packages.NameRequired";
    public const string NameTooLong = "Packages.NameTooLong";
    public const string DescriptionTooLong = "Packages.DescriptionTooLong";
    public const string SessionCountInvalid = "Packages.SessionCountInvalid";
    public const string SessionDurationInvalid = "Packages.SessionDurationInvalid";
    public const string PriceInvalid = "Packages.PriceInvalid";
    public const string ValidityDaysInvalid = "Packages.ValidityDaysInvalid";
    public const string SortOrderInvalid = "Packages.SortOrderInvalid";
    public const string StatusInvalid = "Packages.StatusInvalid";

    public static readonly Error NameAlreadyInUse =
        Error.Conflict("Packages.NameAlreadyInUse", "Another active product already uses this name.");

    public static readonly Error AlreadyActive = Error.Conflict("Packages.AlreadyActive", "The product is already active.");

    public static readonly Error AlreadyInactive = Error.Conflict("Packages.AlreadyInactive", "The product is already inactive.");

    public static readonly Error Inactive = Error.Problem("Packages.Inactive", "The product is inactive and cannot be sold.");

    public static Error NotFound(Guid id) => Error.NotFound("Packages.NotFound", $"Product '{id}' was not found.");
}
