using CoachDili.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoachDili.Infrastructure.Persistence.Configurations;

internal sealed class PracticeSettingsConfiguration : IEntityTypeConfiguration<PracticeSettings>
{
    public void Configure(EntityTypeBuilder<PracticeSettings> builder)
    {
        builder.ToTable("practice_settings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Version).IsRowVersion();

        builder.ComplexProperty(s => s.Practice, practice =>
        {
            practice.Property(p => p.Name).HasMaxLength(PracticeInfo.NameMaxLength);
            practice.Property(p => p.ContactEmail).HasMaxLength(Domain.Common.Email.MaxLength);
            practice.Property(p => p.TimeZone).HasMaxLength(64);
            practice.Property(p => p.Currency).HasMaxLength(3);
            practice.Property(p => p.DefaultLanguage).HasConversion<string>().HasMaxLength(2);
        });
        // Value objects have get-only properties, which EF only maps when they are listed explicitly.
        builder.ComplexProperty(s => s.Scheduling, scheduling =>
        {
            scheduling.Property(x => x.CancellationDeadlineHours);
            scheduling.Property(x => x.MinBookingLeadTimeHours);
            scheduling.Property(x => x.MaxBookingHorizonDays);
            scheduling.Property(x => x.BufferMinutes);
            scheduling.Property(x => x.SlotGranularityMinutes);
            scheduling.Property(x => x.MaxOpenBookingsPerClient);
            scheduling.Property(x => x.ClientSelfBookingEnabled);
        });
        builder.ComplexProperty(s => s.Payments, payments =>
        {
            payments.Property(x => x.OnlinePaymentsEnabled);
            payments.Property(x => x.CheckoutTimeoutMinutes);
        });
        builder.ComplexProperty(s => s.Notifications, notifications =>
        {
            notifications.Property(x => x.NotifyTrainerOnClientBooking);
            notifications.Property(x => x.ReminderHoursBefore);
        });
    }
}
