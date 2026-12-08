using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Packages;

public static class ClientPackageErrors
{
    public const string PriceInvalid = "ClientPackages.PriceInvalid";
    public const string ValidUntilNotLater = "ClientPackages.ValidUntilNotLater";

    public static readonly Error Cancelled = Error.Conflict("ClientPackages.Cancelled", "The client package is cancelled.");

    public static readonly Error AlreadyCancelled =
        Error.Conflict("ClientPackages.AlreadyCancelled", "The client package is already cancelled.");

    public static readonly Error HasFutureAppointments = Error.Problem(
        "ClientPackages.HasFutureAppointments",
        "The client package still has future scheduled appointments. Cancel them first.");

    public static readonly Error NoExpiry =
        Error.Problem("ClientPackages.NoExpiry", "The client package never expires, so it cannot be extended.");

    public static readonly Error NoCreditsLeft = Error.Problem("ClientPackages.NoCreditsLeft", "The client package has no credits left.");

    public static readonly Error NotValidOnDate =
        Error.Problem("ClientPackages.NotValidOnDate", "The client package is not valid on the date of the appointment.");

    public static readonly Error DurationMismatch = Error.Problem(
        "ClientPackages.DurationMismatch",
        "The appointment duration does not match the session duration of the client package.");

    public static readonly Error NoCreditsUsed =
        Error.Conflict("ClientPackages.NoCreditsUsed", "The client package has no used credit to release.");

    public static Error NotFound(Guid id) => Error.NotFound("ClientPackages.NotFound", $"Client package '{id}' was not found.");
}
