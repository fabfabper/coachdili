using CoachDili.Application.Common;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Orders;

namespace CoachDili.Application.Orders.GetMyOrder;

/// <summary>Client view of an own order (polled by the checkout success page).</summary>
/// <param name="ClientPackageId">The package created when the order was paid.</param>
/// <param name="AppointmentId">Book &amp; pay: the booked appointment.</param>
/// <param name="AppointmentStatus">Book &amp; pay: <c>Scheduled</c> once confirmed; <c>HoldExpired</c> after a late payment whose slot was taken.</param>
public sealed record MyOrderDto(
    Guid Id,
    OrderPurpose Purpose,
    string ProductName,
    MoneyDto Amount,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? PaidAt,
    Guid? ClientPackageId,
    Guid? AppointmentId,
    AppointmentStatus? AppointmentStatus);
