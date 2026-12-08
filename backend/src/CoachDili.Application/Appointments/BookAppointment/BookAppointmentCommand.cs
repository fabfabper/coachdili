using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.BookAppointment;

/// <summary>The signed-in client books a slot with a credit (docs/domain.md §5).</summary>
/// <param name="ClientPackageId">The package whose credit is used; null = the default selection (soonest expiring).</param>
public sealed record BookAppointmentCommand(DateTimeOffset Start, Guid? ClientPackageId) : ICommand<Guid>;
