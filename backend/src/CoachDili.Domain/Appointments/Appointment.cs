using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments.Events;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;

namespace CoachDili.Domain.Appointments;

/// <summary>
/// A scheduled 1:1 session (docs/domain.md §4.6). A credit of <see cref="ClientPackageId"/> is reserved while the
/// appointment is <see cref="AppointmentStatus.Scheduled"/> and stays used once it is completed, late-cancelled or a
/// no-show. Overlaps are checked by <see cref="AppointmentConflicts"/> and, as a backstop, by the database.
/// </summary>
public sealed class Appointment : AggregateRoot<AppointmentId>, IAuditable
{
    public const int LocationMaxLength = 200;
    public const int ReasonMaxLength = 500;

    private Appointment(AppointmentId id)
        : base(id)
    {
    }

    private Appointment()
    {
    }

    public ClientId ClientId { get; private set; }

    /// <summary>Null: not covered by a package (trainer-created) or waiting for payment.</summary>
    public ClientPackageId? ClientPackageId { get; private set; }

    /// <summary>UTC.</summary>
    public DateTimeOffset Start { get; private set; }

    /// <summary>UTC, exclusive.</summary>
    public DateTimeOffset End { get; private set; }

    public AppointmentStatus Status { get; private set; }

    /// <summary>Only for <see cref="AppointmentStatus.PendingPayment"/>.</summary>
    public DateTimeOffset? HoldExpiresAt { get; private set; }

    public AppointmentParty BookedBy { get; private set; }

    public string? Location { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public AppointmentParty? CancelledBy { get; private set; }

    public string? CancellationReason { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c> concurrency token.</summary>
    public uint Version { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    public int DurationMinutes => (int)(End - Start).TotalMinutes;

    /// <summary>Whether the appointment occupies its time: scheduled, or a payment hold that has not expired.</summary>
    public bool IsBlocking(DateTimeOffset now) =>
        Status == AppointmentStatus.Scheduled || (Status == AppointmentStatus.PendingPayment && HoldExpiresAt > now);

    /// <summary>
    /// Creates a <see cref="AppointmentStatus.Scheduled"/> appointment. With a <paramref name="clientPackage"/> one of
    /// its credits is reserved; clients must always book with one. Only the trainer may create past appointments.
    /// </summary>
    /// <param name="startDate">The date of <paramref name="start"/> in the practice time zone (package validity).</param>
    public static Result<Appointment> Schedule(
        Client client,
        DateTimeOffset start,
        int durationMinutes,
        ClientPackage? clientPackage,
        DateOnly startDate,
        AppointmentParty bookedBy,
        string? location,
        DateTimeOffset now)
    {
        var created = Create(client, start, durationMinutes, bookedBy, location, now);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var appointment = created.Value;
        if (clientPackage is null)
        {
            if (bookedBy == AppointmentParty.Client)
            {
                return AppointmentErrors.PackageRequired;
            }
        }
        else
        {
            var reserved = appointment.UseCreditOf(clientPackage, startDate);
            if (reserved.IsFailure)
            {
                return reserved.Error;
            }
        }

        appointment.Raise(new AppointmentBooked(appointment.Id));
        return appointment;
    }

    /// <summary>Holds a slot for the client while they pay a single session (book &amp; pay).</summary>
    /// <param name="holdDuration"><c>Payments.CheckoutTimeoutMinutes</c>.</param>
    public static Result<Appointment> HoldForPayment(
        Client client,
        DateTimeOffset start,
        int durationMinutes,
        DateTimeOffset now,
        TimeSpan holdDuration)
    {
        var created = Create(client, start, durationMinutes, AppointmentParty.Client, location: null, now);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var appointment = created.Value;
        appointment.Status = AppointmentStatus.PendingPayment;
        appointment.HoldExpiresAt = now + holdDuration;
        return appointment;
    }

    /// <summary>
    /// The single session was paid: the credit of the new package is assigned. Also allowed after the hold expired
    /// (late payment), as long as the caller made sure the slot is still free.
    /// </summary>
    public Result ConfirmPayment(ClientPackage clientPackage, DateOnly startDate)
    {
        if (Status is not (AppointmentStatus.PendingPayment or AppointmentStatus.HoldExpired))
        {
            return AppointmentErrors.InvalidStatusTransition(Status, AppointmentStatus.Scheduled);
        }

        var reserved = UseCreditOf(clientPackage, startDate);
        if (reserved.IsFailure)
        {
            return reserved;
        }

        Status = AppointmentStatus.Scheduled;
        HoldExpiresAt = null;
        Raise(new AppointmentBooked(Id));
        return Result.Success();
    }

    /// <summary>The payment hold ended (order expired/cancelled or <see cref="HoldExpiresAt"/> passed).</summary>
    public Result ExpireHold()
    {
        if (Status != AppointmentStatus.PendingPayment)
        {
            return AppointmentErrors.InvalidStatusTransition(Status, AppointmentStatus.HoldExpired);
        }

        Status = AppointmentStatus.HoldExpired;
        return Result.Success();
    }

    /// <summary>
    /// The trainer cancels at any time and the credit is released. A client cancels only before the start: before the
    /// <paramref name="deadline"/> the credit is released (<see cref="AppointmentStatus.Cancelled"/>), after it the
    /// credit is used (<see cref="AppointmentStatus.LateCancelled"/>).
    /// </summary>
    /// <param name="deadline"><c>Scheduling.CancellationDeadlineHours</c> before <see cref="Start"/>.</param>
    /// <param name="clientPackage">The package of <see cref="ClientPackageId"/> (required if set).</param>
    public Result Cancel(AppointmentParty by, string? reason, DateTimeOffset now, TimeSpan deadline, ClientPackage? clientPackage)
    {
        if (Status != AppointmentStatus.Scheduled)
        {
            return AppointmentErrors.InvalidStatusTransition(Status, AppointmentStatus.Cancelled);
        }

        if (by == AppointmentParty.Client && now >= Start)
        {
            return AppointmentErrors.AlreadyStarted;
        }

        var late = by == AppointmentParty.Client && now > Start - deadline;
        return late
            ? CancelWith(AppointmentStatus.LateCancelled, by, reason, now)
            : CancelReleasingCredit(by, reason, now, clientPackage);
    }

    /// <summary>The trainer records a late cancellation explicitly: the credit is used.</summary>
    public Result CancelLate(string? reason, DateTimeOffset now)
    {
        if (Status != AppointmentStatus.Scheduled)
        {
            return AppointmentErrors.InvalidStatusTransition(Status, AppointmentStatus.LateCancelled);
        }

        return CancelWith(AppointmentStatus.LateCancelled, AppointmentParty.Trainer, reason, now);
    }

    /// <summary>Moves a scheduled appointment (same duration). Its package must be valid on the new date.</summary>
    /// <param name="startDate">The date of <paramref name="start"/> in the practice time zone.</param>
    /// <param name="clientPackage">The package of <see cref="ClientPackageId"/> (required if set).</param>
    public Result Reschedule(DateTimeOffset start, DateOnly startDate, ClientPackage? clientPackage)
    {
        if (Status != AppointmentStatus.Scheduled)
        {
            return AppointmentErrors.NotScheduled;
        }

        if (ClientPackageId is { } packageId)
        {
            if (clientPackage?.Id != packageId)
            {
                throw new ArgumentException("The package of the appointment is required to check its validity.", nameof(clientPackage));
            }

            if (!clientPackage.IsValidOn(startDate))
            {
                return ClientPackageErrors.NotValidOnDate;
            }
        }

        var duration = End - Start;
        Start = start.ToUniversalTime();
        End = Start + duration;
        return Result.Success();
    }

    /// <summary>The client attended. Only after the start; also corrects a no-show.</summary>
    public Result Complete(DateTimeOffset now) => MarkAttendance(AppointmentStatus.Completed, AppointmentStatus.NoShow, now);

    /// <summary>The client did not attend (credit used). Only after the start; also corrects a completion.</summary>
    public Result MarkNoShow(DateTimeOffset now) => MarkAttendance(AppointmentStatus.NoShow, AppointmentStatus.Completed, now);

    private static Result<Appointment> Create(
        Client client,
        DateTimeOffset start,
        int durationMinutes,
        AppointmentParty bookedBy,
        string? location,
        DateTimeOffset now)
    {
        if (client.IsArchived)
        {
            return ClientErrors.Archived;
        }

        var trimmedLocation = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        var errors = new FieldErrors()
            .Require(
                durationMinutes is >= Package.MinSessionDurationMinutes and <= Package.MaxSessionDurationMinutes
                    && durationMinutes % Package.SessionDurationStepMinutes == 0,
                "durationMinutes",
                AppointmentErrors.DurationInvalid)
            .Require(trimmedLocation is null || trimmedLocation.Length <= LocationMaxLength, "location", AppointmentErrors.LocationTooLong);
        if (errors.HasErrors)
        {
            return errors.ToError();
        }

        if (bookedBy == AppointmentParty.Client && start <= now)
        {
            return AppointmentErrors.InPast;
        }

        var utcStart = start.ToUniversalTime();
        return new Appointment(AppointmentId.New())
        {
            ClientId = client.Id,
            Start = utcStart,
            End = utcStart.AddMinutes(durationMinutes),
            Status = AppointmentStatus.Scheduled,
            BookedBy = bookedBy,
            Location = trimmedLocation,
        };
    }

    private Result UseCreditOf(ClientPackage clientPackage, DateOnly startDate)
    {
        if (clientPackage.ClientId != ClientId)
        {
            return ClientPackageErrors.NotFound(clientPackage.Id.Value);
        }

        var reserved = clientPackage.ReserveCredit(startDate, DurationMinutes);
        if (reserved.IsSuccess)
        {
            ClientPackageId = clientPackage.Id;
        }

        return reserved;
    }

    private Result CancelReleasingCredit(AppointmentParty by, string? reason, DateTimeOffset now, ClientPackage? clientPackage)
    {
        if (ClientPackageId is { } packageId)
        {
            if (clientPackage?.Id != packageId)
            {
                throw new ArgumentException("The package of the appointment is required to release its credit.", nameof(clientPackage));
            }

            var validated = ValidateReason(reason);
            if (validated.IsFailure)
            {
                return validated;
            }

            var released = clientPackage.ReleaseCredit();
            if (released.IsFailure)
            {
                return released;
            }
        }

        return CancelWith(AppointmentStatus.Cancelled, by, reason, now);
    }

    private Result CancelWith(AppointmentStatus status, AppointmentParty by, string? reason, DateTimeOffset now)
    {
        var validated = ValidateReason(reason);
        if (validated.IsFailure)
        {
            return validated;
        }

        Status = status;
        CancelledAt = now;
        CancelledBy = by;
        CancellationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        Raise(new AppointmentCancelled(Id));
        return Result.Success();
    }

    private static Result ValidateReason(string? reason) =>
        reason is not null && reason.Trim().Length > ReasonMaxLength
            ? new FieldErrors().Add("reason", AppointmentErrors.ReasonTooLong).ToError()
            : Result.Success();

    private Result MarkAttendance(AppointmentStatus target, AppointmentStatus correctable, DateTimeOffset now)
    {
        if (Status != AppointmentStatus.Scheduled && Status != correctable)
        {
            return AppointmentErrors.InvalidStatusTransition(Status, target);
        }

        if (now < Start)
        {
            return AppointmentErrors.NotStartedYet;
        }

        Status = target;
        return Result.Success();
    }
}
