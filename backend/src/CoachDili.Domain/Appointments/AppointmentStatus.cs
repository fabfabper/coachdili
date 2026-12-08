namespace CoachDili.Domain.Appointments;

public enum AppointmentStatus
{
    /// <summary>Slot held while the client pays a single session (book &amp; pay).</summary>
    PendingPayment,
    Scheduled,
    Completed,

    /// <summary>Cancelled in time: the credit was released.</summary>
    Cancelled,

    /// <summary>Cancelled after the deadline (or marked so by the trainer): the credit is used.</summary>
    LateCancelled,
    NoShow,

    /// <summary>The payment hold ended without payment; the slot is free again.</summary>
    HoldExpired,
}
