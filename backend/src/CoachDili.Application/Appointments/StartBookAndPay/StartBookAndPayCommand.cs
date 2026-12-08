using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Appointments.StartBookAndPay;

/// <summary>
/// The signed-in client books a slot and pays the single session <paramref name="PackageId"/> online (docs/domain.md §5):
/// the slot is held while they pay. A pending book &amp; pay of the client is cancelled first.
/// </summary>
/// <param name="Start">One of the slots from <c>GET /api/me/slots?packageId=…</c>.</param>
public sealed record StartBookAndPayCommand(Guid PackageId, DateTimeOffset Start) : ICommand<BookAndPayResponse>;

/// <param name="CheckoutUrl">Where the client is redirected to pay.</param>
public sealed record BookAndPayResponse(Guid OrderId, Guid AppointmentId, Uri CheckoutUrl, DateTimeOffset HoldExpiresAt);
