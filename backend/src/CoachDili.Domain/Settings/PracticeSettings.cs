using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Settings;

/// <summary>
/// The trainer-editable business configuration (docs/settings.md). There is exactly one row
/// (<see cref="PracticeSettingsId.Singleton"/>). Changes apply to future actions only.
/// </summary>
public sealed class PracticeSettings : AggregateRoot<PracticeSettingsId>, IAuditable
{
    private PracticeSettings(PracticeSettingsId id)
        : base(id)
    {
    }

    private PracticeSettings()
    {
    }

    public PracticeInfo Practice { get; private set; } = null!;

    public SchedulingSettings Scheduling { get; private set; } = null!;

    public PaymentSettings Payments { get; private set; } = null!;

    public NotificationSettings Notifications { get; private set; } = null!;

    /// <summary>Optimistic concurrency token (PostgreSQL <c>xmin</c>).</summary>
    public uint Version { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    /// <param name="contactEmail">Initial contact email (from the seed configuration); ignored when invalid.</param>
    public static PracticeSettings CreateDefault(string? contactEmail) => new(PracticeSettingsId.Singleton)
    {
        Practice = PracticeInfo.Default(contactEmail),
        Scheduling = SchedulingSettings.Default,
        Payments = PaymentSettings.Default,
        Notifications = NotificationSettings.Default,
    };

    /// <summary>Replaces all settings.</summary>
    /// <param name="currencyInUse">True once any product, order or payment exists; the currency can no longer change.</param>
    public Result Update(
        PracticeInfo practice,
        SchedulingSettings scheduling,
        PaymentSettings payments,
        NotificationSettings notifications,
        bool currencyInUse)
    {
        if (currencyInUse && practice.Currency != Practice.Currency)
        {
            return new FieldErrors("practice").Add("currency", SettingsErrors.CurrencyLocked).ToError();
        }

        Practice = practice;
        Scheduling = scheduling;
        Payments = payments;
        Notifications = notifications;
        Raise(new PracticeSettingsChanged());
        return Result.Success();
    }
}
