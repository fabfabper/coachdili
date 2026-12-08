using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Appointments;

public static class AppointmentErrors
{
    public const string DurationInvalid = "Appointments.DurationInvalid";
    public const string LocationTooLong = "Appointments.LocationTooLong";
    public const string ReasonTooLong = "Appointments.ReasonTooLong";

    /// <summary>Name of the PostgreSQL exclusion constraint that backs <see cref="Overlap"/>.</summary>
    public const string NoOverlapConstraint = "ex_appointments_no_overlap";

    public static readonly Error Overlap =
        Error.Conflict("Appointments.Overlap", "The appointment overlaps another appointment.");

    public static readonly Error BufferConflict = Error.Conflict(
        "Appointments.BufferConflict",
        "The appointment does not leave the required buffer to another appointment.");

    public static readonly Error SelfBookingDisabled = Error.Conflict(
        "Appointments.SelfBookingDisabled",
        "Clients cannot book appointments themselves at the moment.");

    public static readonly Error OutsideAvailability =
        Error.Problem("Appointments.OutsideAvailability", "The appointment is outside the availability.");

    public static readonly Error DuringTimeOff =
        Error.Problem("Appointments.DuringTimeOff", "The appointment overlaps time off.");

    public static readonly Error NoUsablePackage = Error.Problem(
        "Appointments.NoUsablePackage",
        "The client has no package that can cover this appointment.");

    public static readonly Error NotScheduled =
        Error.Conflict("Appointments.NotScheduled", "Only scheduled appointments can be changed like this.");

    public static readonly Error TooShortNotice = Error.Problem(
        "Appointments.TooShortNotice",
        "The appointment starts too soon to be booked online.");

    public static readonly Error TooFarAhead =
        Error.Problem("Appointments.TooFarAhead", "The appointment is too far in the future to be booked.");

    public static readonly Error NotASlot =
        Error.Problem("Appointments.NotASlot", "The start time is not one of the offered slots.");

    public static readonly Error TooManyOpenBookings = Error.Problem(
        "Appointments.TooManyOpenBookings",
        "The maximum number of open bookings has been reached.");

    public static readonly Error InPast = Error.Problem("Appointments.InPast", "The appointment must start in the future.");

    public static readonly Error PackageRequired =
        Error.Problem("Appointments.PackageRequired", "Clients can only book with a credit of one of their packages.");

    public static readonly Error AlreadyStarted =
        Error.Problem("Appointments.AlreadyStarted", "The appointment has already started.");

    public static readonly Error NotStartedYet =
        Error.Problem("Appointments.NotStartedYet", "The appointment has not started yet.");

    public static Error InvalidStatusTransition(AppointmentStatus from, AppointmentStatus to) => Error.Conflict(
        "Appointments.InvalidStatusTransition",
        $"An appointment in status {from} cannot become {to}.");

    public static Error NotFound(Guid id) => Error.NotFound("Appointments.NotFound", $"Appointment '{id}' was not found.");
}
