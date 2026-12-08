using CoachDili.Application.Abstractions.Email;

namespace CoachDili.Application.Appointments.Notifications;

/// <summary>To the client: an appointment was booked (by them or the trainer, or confirmed after payment).</summary>
/// <param name="TimeZone">Practice time zone; times are shown in it.</param>
public sealed record AppointmentBookedEmail(
    string FirstName,
    DateTimeOffset Start,
    DateTimeOffset End,
    string TimeZone,
    string? Location) : IEmailModel;

/// <summary>To the client: an appointment was cancelled.</summary>
/// <param name="CreditUsed">Late cancellation: the credit is used.</param>
/// <param name="Reason">Only given when the trainer cancelled.</param>
public sealed record AppointmentCancelledEmail(
    string FirstName,
    DateTimeOffset Start,
    DateTimeOffset End,
    string TimeZone,
    bool CancelledByTrainer,
    bool CreditUsed,
    string? Reason) : IEmailModel;

/// <summary>To the client: the payment arrived after the slot was given away; the paid credit can be used to rebook.</summary>
public sealed record BookAndPaySlotUnavailableEmail(string FirstName, DateTimeOffset Start, string TimeZone) : IEmailModel;

public enum TrainerAppointmentNotice
{
    BookedByClient,
    CancelledByClient,
    LateCancelledByClient,
    LatePaymentSlotUnavailable,
}

/// <summary>To the trainer (<c>Practice.ContactEmail</c>): something happened to an appointment that the client did.</summary>
public sealed record TrainerAppointmentEmail(
    TrainerAppointmentNotice Notice,
    string ClientName,
    DateTimeOffset Start,
    DateTimeOffset End,
    string TimeZone) : IEmailModel;
