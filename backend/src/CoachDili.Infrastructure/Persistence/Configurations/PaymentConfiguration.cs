using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.HasOne<Client>().WithMany().HasForeignKey(p => p.ClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClientPackage>().WithMany().HasForeignKey(p => p.ClientPackageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.ClientId, p.PaidAt });
        builder.HasOne<Order>().WithOne().HasForeignKey<Payment>(p => p.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.OrderId).IsUnique();
        builder.Property(p => p.StripePaymentIntentId).HasMaxLength(Order.StripeIdMaxLength);
        builder.HasIndex(p => p.StripePaymentIntentId).IsUnique();

        builder.ComplexProperty(p => p.Amount, amount =>
        {
            amount.Property(m => m.Amount).HasPrecision(10, 2);
            amount.Property(m => m.Currency).HasMaxLength(3);
        });
        builder.ComplexProperty(p => p.RefundedAmount, refunded =>
        {
            refunded.Property(m => m.Amount).HasPrecision(10, 2);
            refunded.Property(m => m.Currency).HasMaxLength(3);
        });
        builder.Property(p => p.Method).HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.Note).HasMaxLength(Payment.NoteMaxLength);
        builder.Property(p => p.VoidReason).HasMaxLength(Payment.VoidReasonMaxLength);

        builder.Ignore(p => p.NetAmount);
    }
}
