using CoachDili.Domain.Clients;
using CoachDili.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

internal sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.ToTable("clients");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.FirstName).HasMaxLength(Client.NameMaxLength);
        builder.Property(c => c.LastName).HasMaxLength(Client.NameMaxLength);
        // Email is stored normalized (lower case), so a plain unique index enforces case-insensitive uniqueness.
        builder.Property(c => c.Email)
            .HasConversion(email => email.Value, value => Domain.Common.Email.Create(value).Value)
            .HasMaxLength(Domain.Common.Email.MaxLength);
        builder.HasIndex(c => c.Email).IsUnique();
        builder.Property(c => c.Phone).HasMaxLength(Client.PhoneMaxLength);
        builder.Property(c => c.TrainerNotes).HasMaxLength(Client.TrainerNotesMaxLength);
        builder.Property(c => c.PreferredLanguage).HasConversion<string>().HasMaxLength(2);
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(c => new { c.Status, c.LastName, c.FirstName });

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<Client>(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.UserId).IsUnique();

        builder.Ignore(c => c.IsArchived);
    }
}
