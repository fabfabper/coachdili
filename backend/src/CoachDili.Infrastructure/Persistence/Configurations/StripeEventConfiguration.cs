using CoachDili.Infrastructure.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

internal sealed class StripeEventConfiguration : IEntityTypeConfiguration<StripeEvent>
{
    public void Configure(EntityTypeBuilder<StripeEvent> builder)
    {
        builder.ToTable("stripe_events");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.EventId).HasMaxLength(StripeEvent.EventIdMaxLength);
        builder.HasIndex(e => e.EventId).IsUnique();
        builder.Property(e => e.Type).HasMaxLength(StripeEvent.TypeMaxLength);
        builder.Property(e => e.LastError).HasMaxLength(StripeEvent.LastErrorMaxLength);
        // Supports the processor's claim query (pending events by due time).
        builder.HasIndex(e => e.NextAttemptAt).HasFilter("processed_at IS NULL AND failed_at IS NULL");
    }
}
