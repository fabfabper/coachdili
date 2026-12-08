using CoachDili.Domain.Packages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

internal sealed class PackageConfiguration : IEntityTypeConfiguration<Package>
{
    public void Configure(EntityTypeBuilder<Package> builder)
    {
        builder.ToTable("packages");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.Name).HasMaxLength(Package.NameMaxLength);
        builder.Property(p => p.Description).HasMaxLength(Package.DescriptionMaxLength);
        builder.ComplexProperty(p => p.Price, price =>
        {
            price.Property(m => m.Amount).HasPrecision(10, 2);
            price.Property(m => m.Currency).HasMaxLength(3);
        });

        // Backstop for exact duplicates; the handlers check case-insensitive uniqueness among active products.
        builder.HasIndex(p => p.Name).IsUnique().HasFilter("is_active");
        builder.HasIndex(p => new { p.IsActive, p.SortOrder });
    }
}
