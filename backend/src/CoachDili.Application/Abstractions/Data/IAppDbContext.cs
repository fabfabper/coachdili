using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using CoachDili.Domain.Scheduling;
using CoachDili.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Abstractions.Data;

/// <summary>
/// Unit of work over the application database (ADR-0003). Aggregate <c>DbSet</c>s are added per feature.
/// Only <see cref="Messaging.Decorators.TransactionDecorator"/> calls <see cref="SaveChangesAsync"/>.
/// </summary>
public interface IAppDbContext
{
    DbSet<Client> Clients { get; }

    DbSet<Package> Packages { get; }

    DbSet<ClientPackage> ClientPackages { get; }

    DbSet<Payment> Payments { get; }

    DbSet<Order> Orders { get; }

    DbSet<Appointment> Appointments { get; }

    DbSet<PracticeSettings> PracticeSettings { get; }

    DbSet<WeeklyAvailability> WeeklyAvailability { get; }

    DbSet<TimeOff> TimeOffs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
