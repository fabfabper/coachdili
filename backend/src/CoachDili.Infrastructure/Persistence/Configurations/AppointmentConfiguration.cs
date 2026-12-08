using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

/// <remarks>
/// The migration <c>AddAppointments</c> also creates the exclusion constraint
/// <see cref="AppointmentErrors.NoOverlapConstraint"/> (EF Core cannot model it): blocking appointments never overlap,
/// even when two bookings race. The buffer is a setting and is checked by the handlers only.
/// </remarks>
internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("appointments", table =>
        {
            table.HasCheckConstraint("ck_appointments_end_after_start", "\"end\" > start");
            table.HasCheckConstraint(
                "ck_appointments_hold",
                "status <> 'PendingPayment' OR hold_expires_at IS NOT NULL");
        });
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Version).IsRowVersion();

        builder.HasOne<Client>().WithMany().HasForeignKey(a => a.ClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClientPackage>().WithMany().HasForeignKey(a => a.ClientPackageId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.BookedBy).HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.CancelledBy).HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.Location).HasMaxLength(Appointment.LocationMaxLength);
        builder.Property(a => a.CancellationReason).HasMaxLength(Appointment.ReasonMaxLength);
        builder.Ignore(a => a.DurationMinutes);

        builder.HasIndex(a => new { a.ClientId, a.Start });
        builder.HasIndex(a => new { a.ClientPackageId, a.Status });
        builder.HasIndex(a => new { a.Status, a.Start });
        builder.HasIndex(a => new { a.Status, a.HoldExpiresAt });
    }
}
