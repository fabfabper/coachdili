using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.ExpireHolds;

/// <summary>
/// Safety net for lost or late provider events (docs/payments.md §5): expires up to <paramref name="BatchSize"/> pending
/// orders whose <c>ExpiresAt</c> passed (releasing their holds) and payment holds whose <c>HoldExpiresAt</c> passed.
/// Returns how many were expired.
/// </summary>
public sealed record ExpireHoldsCommand(int BatchSize) : ICommand<int>;
