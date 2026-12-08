using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.CreateAppointment;

/// <summary>The trainer schedules an appointment for a client.</summary>
/// <param name="ClientPackageId">The package whose credit is used; null = the default selection (docs/domain.md §4.3).</param>
/// <param name="WithoutPackage">Not covered by a package (no credit is used); <paramref name="ClientPackageId"/> must be null.</param>
/// <param name="AllowRuleOverride">Ignore the buffer, the availability and time off (never a real overlap).</param>
public sealed record CreateAppointmentCommand(
    Guid ClientId,
    DateTimeOffset Start,
    int DurationMinutes,
    Guid? ClientPackageId,
    bool WithoutPackage,
    string? Location,
    bool AllowRuleOverride) : ICommand<Guid>;
