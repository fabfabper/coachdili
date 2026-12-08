using CoachDili.Application.Abstractions.Data;
using CoachDili.Domain.Appointments;

namespace CoachDili.Application.Appointments;

/// <summary>Trainer view of an appointment.</summary>
/// <param name="PackageName">Name of the package whose credit covers it; null = not covered (or waiting for payment).</param>
/// <param name="End">Exclusive.</param>
public sealed record AppointmentDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    Guid? ClientPackageId,
    string? PackageName,
    DateTimeOffset Start,
    DateTimeOffset End,
    AppointmentStatus Status,
    DateTimeOffset? HoldExpiresAt,
    AppointmentParty BookedBy,
    string? Location,
    DateTimeOffset? CancelledAt,
    AppointmentParty? CancelledBy,
    string? CancellationReason,
    uint Version);

internal static class AppointmentDtoQueries
{
    public static IQueryable<AppointmentDto> ToDtos(this IQueryable<Appointment> appointments, IAppDbContext db) =>
        appointments.Select(a => new AppointmentDto(
            a.Id.Value,
            a.ClientId.Value,
            db.Clients.Where(c => c.Id == a.ClientId).Select(c => c.FirstName + " " + c.LastName).First(),
            a.ClientPackageId == null ? null : a.ClientPackageId.Value.Value,
            db.ClientPackages.Where(p => p.Id == a.ClientPackageId).Select(p => p.Name).FirstOrDefault(),
            a.Start,
            a.End,
            a.Status,
            a.HoldExpiresAt,
            a.BookedBy,
            a.Location,
            a.CancelledAt,
            a.CancelledBy,
            a.CancellationReason,
            a.Version));
}
