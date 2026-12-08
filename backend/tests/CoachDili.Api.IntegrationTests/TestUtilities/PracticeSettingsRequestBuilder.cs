using CoachDili.Api.Endpoints;
using CoachDili.Application.Abstractions.Settings;

namespace CoachDili.Api.IntegrationTests.TestUtilities;

/// <summary>A valid settings update with explicit values (never relies on the seeded defaults).</summary>
public sealed class PracticeSettingsRequestBuilder
{
    private PracticeInfoDto _practice = new("Studio Dili", "info@dili.test", "Europe/Zurich", "CHF", "de");
    private SchedulingSettingsDto _scheduling = new(12, 6, 60, 10, 30, 3, ClientSelfBookingEnabled: true);
    private PaymentSettingsDto _payments = new(OnlinePaymentsEnabled: true, CheckoutTimeoutMinutes: 45);
    private NotificationSettingsDto _notifications = new(NotifyTrainerOnClientBooking: false, ReminderHoursBefore: 24);

    public PracticeSettingsRequestBuilder WithPractice(Func<PracticeInfoDto, PracticeInfoDto> change)
    {
        _practice = change(_practice);
        return this;
    }

    public PracticeSettingsRequestBuilder WithScheduling(Func<SchedulingSettingsDto, SchedulingSettingsDto> change)
    {
        _scheduling = change(_scheduling);
        return this;
    }

    public PracticeSettingsRequestBuilder WithPayments(Func<PaymentSettingsDto, PaymentSettingsDto> change)
    {
        _payments = change(_payments);
        return this;
    }

    public PracticeSettingsRequestBuilder WithNotifications(Func<NotificationSettingsDto, NotificationSettingsDto> change)
    {
        _notifications = change(_notifications);
        return this;
    }

    public UpdatePracticeSettingsRequest Build(uint version) => new(version, _practice, _scheduling, _payments, _notifications);
}
