using CoachDili.Domain.Clients;
using CoachDili.Infrastructure.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

internal sealed class StripeCustomerConfiguration : IEntityTypeConfiguration<StripeCustomer>
{
    public void Configure(EntityTypeBuilder<StripeCustomer> builder)
    {
        builder.ToTable("stripe_customers");
        builder.HasKey(c => c.ClientId);
        builder.Property(c => c.CustomerId).HasMaxLength(StripeCustomer.CustomerIdMaxLength);
        builder.HasIndex(c => c.CustomerId).IsUnique();
        builder.HasOne<Client>().WithOne().HasForeignKey<StripeCustomer>(c => c.ClientId).OnDelete(DeleteBehavior.Restrict);
    }
}
