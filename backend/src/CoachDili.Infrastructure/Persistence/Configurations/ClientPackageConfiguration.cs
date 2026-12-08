using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

internal sealed class ClientPackageConfiguration : IEntityTypeConfiguration<ClientPackage>
{
    public void Configure(EntityTypeBuilder<ClientPackage> builder)
    {
        builder.ToTable("client_packages", table =>
        {
            table.HasCheckConstraint("ck_client_packages_used_credits", "used_credits >= 0 AND used_credits <= session_count");
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Version).IsRowVersion();

        builder.HasOne<Client>().WithMany().HasForeignKey(p => p.ClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Package>().WithMany().HasForeignKey(p => p.PackageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.ClientId, p.SoldAt });
        builder.HasOne<Order>().WithOne().HasForeignKey<ClientPackage>(p => p.OrderId).OnDelete(DeleteBehavior.Restrict);
        // Exactly one ClientPackage per paid order, even if fulfilment runs twice concurrently.
        builder.HasIndex(p => p.OrderId).IsUnique();

        builder.Property(p => p.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.Name).HasMaxLength(Package.NameMaxLength);
        builder.Property(p => p.Source).HasConversion<string>().HasMaxLength(16);
        builder.ComplexProperty(p => p.Price, price =>
        {
            price.Property(m => m.Amount).HasPrecision(10, 2);
            price.Property(m => m.Currency).HasMaxLength(3);
        });

        builder.Ignore(p => p.RemainingCredits);
        builder.Ignore(p => p.IsCancelled);
    }
}
