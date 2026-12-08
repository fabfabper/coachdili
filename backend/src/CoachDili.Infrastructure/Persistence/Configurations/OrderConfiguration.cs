using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Version).IsRowVersion();

        builder.HasOne<Client>().WithMany().HasForeignKey(o => o.ClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Package>().WithMany().HasForeignKey(o => o.PackageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(o => new { o.ClientId, o.CreatedAt });
        builder.HasIndex(o => new { o.Status, o.CreatedAt });
        builder.HasIndex(o => new { o.Status, o.ExpiresAt });
        // Book & pay: exactly one order holds an appointment.
        builder.HasOne<Appointment>().WithOne().HasForeignKey<Order>(o => o.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(o => o.AppointmentId).IsUnique();

        builder.Property(o => o.Purpose).HasConversion<string>().HasMaxLength(16);
        builder.Property(o => o.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(o => o.ProductName).HasMaxLength(Package.NameMaxLength);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(16);
        builder.ComplexProperty(o => o.Amount, amount =>
        {
            amount.Property(m => m.Amount).HasPrecision(10, 2);
            amount.Property(m => m.Currency).HasMaxLength(3);
        });

        builder.Property(o => o.StripeCheckoutSessionId).HasMaxLength(Order.StripeIdMaxLength);
        builder.HasIndex(o => o.StripeCheckoutSessionId).IsUnique();
        builder.Property(o => o.StripePaymentIntentId).HasMaxLength(Order.StripeIdMaxLength);

        builder.Ignore(o => o.IsPending);
    }
}
