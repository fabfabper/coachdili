using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Common;
using CoachDili.Domain.Settings;
using Shouldly;

namespace CoachDili.Domain.Tests.Settings;

public sealed class PracticeSettingsTests
{
    [Fact]
    public void CreateDefault_UsesTheDocumentedDefaults()
    {
        var settings = PracticeSettings.CreateDefault("Trainer@Example.com");

        settings.Id.ShouldBe(PracticeSettingsId.Singleton);
        settings.Practice.Name.ShouldBe("CoachDili");
        settings.Practice.ContactEmail.ShouldBe("trainer@example.com");
        settings.Practice.TimeZone.ShouldBe("Europe/Zurich");
        settings.Practice.Currency.ShouldBe("CHF");
        settings.Practice.DefaultLanguage.ShouldBe(Language.De);
        settings.Scheduling.ShouldBe(Scheduling(24, 24, 56, 15, 30, 4, clientSelfBookingEnabled: true));
        settings.Payments.ShouldBe(PaymentSettings.Create(onlinePaymentsEnabled: true, checkoutTimeoutMinutes: 30).Value);
        settings.Notifications.ShouldBe(NotificationSettings.Create(notifyTrainerOnClientBooking: true, reminderHoursBefore: null).Value);
        settings.DomainEvents.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-an-email")]
    public void CreateDefault_WithoutValidContactEmail_LeavesItEmpty(string? email) =>
        PracticeSettings.CreateDefault(email).Practice.ContactEmail.ShouldBeNull();

    [Fact]
    public void PracticeInfoCreate_ValidInput_IsNormalized()
    {
        var practice = PracticeInfo.Create("  Studio Dili ", " Info@Dili.CH ", "Europe/Berlin", " eur ", "EN").Value;

        practice.Name.ShouldBe("Studio Dili");
        practice.ContactEmail.ShouldBe("info@dili.ch");
        practice.TimeZone.ShouldBe("Europe/Berlin");
        practice.Currency.ShouldBe("EUR");
        practice.DefaultLanguage.ShouldBe(Language.En);
    }

    [Fact]
    public void PracticeInfoCreate_EmptyContactEmail_IsAllowed() =>
        PracticeInfo.Create("Studio", "  ", "Europe/Zurich", "CHF", "de").Value.ContactEmail.ShouldBeNull();

    [Theory]
    [InlineData("", "a@b.ch", "Europe/Zurich", "CHF", "de", "practice.name", SettingsErrors.NameRequired)]
    [InlineData("x", "a@b.ch", "Europe/Zurich", "CHF", "de", null, null)]
    [InlineData("Studio", "not-an-email", "Europe/Zurich", "CHF", "de", "practice.contactEmail", "Email.Invalid")]
    [InlineData("Studio", "a@b.ch", "Mars/Olympus", "CHF", "de", "practice.timeZone", SettingsErrors.TimeZoneInvalid)]
    [InlineData("Studio", "a@b.ch", "", "CHF", "de", "practice.timeZone", SettingsErrors.TimeZoneInvalid)]
    [InlineData("Studio", "a@b.ch", "Europe/Zurich", "JPY", "de", "practice.currency", SettingsErrors.CurrencyUnsupported)]
    [InlineData("Studio", "a@b.ch", "Europe/Zurich", "CHF", "fr", "practice.defaultLanguage", SettingsErrors.LanguageInvalid)]
    public void PracticeInfoCreate_ReportsTheInvalidField(
        string name, string email, string timeZone, string currency, string language, string? field, string? code)
    {
        var result = PracticeInfo.Create(name, email, timeZone, currency, language);

        if (field is null)
        {
            result.IsSuccess.ShouldBeTrue();
            return;
        }

        var errors = result.Error.ShouldBeOfType<ValidationError>().Errors;
        errors.Keys.ShouldBe([field]);
        errors[field].ShouldBe([code!]);
    }

    [Fact]
    public void PracticeInfoCreate_NameLongerThan100_IsRejected()
    {
        PracticeInfo.Create(new string('a', 100), null, "Europe/Zurich", "CHF", "de").IsSuccess.ShouldBeTrue();

        var result = PracticeInfo.Create(new string('a', 101), null, "Europe/Zurich", "CHF", "de");

        result.Error.ShouldBeOfType<ValidationError>().Errors["practice.name"].ShouldBe([SettingsErrors.NameTooLong]);
    }

    [Theory]
    [InlineData("cancellationDeadlineHours", 0, true)]
    [InlineData("cancellationDeadlineHours", 168, true)]
    [InlineData("cancellationDeadlineHours", -1, false)]
    [InlineData("cancellationDeadlineHours", 169, false)]
    [InlineData("minBookingLeadTimeHours", 0, true)]
    [InlineData("minBookingLeadTimeHours", 168, true)]
    [InlineData("minBookingLeadTimeHours", 169, false)]
    [InlineData("maxBookingHorizonDays", 1, true)]
    [InlineData("maxBookingHorizonDays", 365, true)]
    [InlineData("maxBookingHorizonDays", 0, false)]
    [InlineData("maxBookingHorizonDays", 366, false)]
    [InlineData("bufferMinutes", 0, true)]
    [InlineData("bufferMinutes", 120, true)]
    [InlineData("bufferMinutes", 125, false)]
    [InlineData("maxOpenBookingsPerClient", 1, true)]
    [InlineData("maxOpenBookingsPerClient", 50, true)]
    [InlineData("maxOpenBookingsPerClient", 0, false)]
    [InlineData("maxOpenBookingsPerClient", 51, false)]
    public void SchedulingCreate_ChecksRanges(string field, int value, bool valid)
    {
        int Pick(string name, int fallback) => name == field ? value : fallback;

        var result = SchedulingSettings.Create(
            Pick("cancellationDeadlineHours", 24),
            Pick("minBookingLeadTimeHours", 24),
            Pick("maxBookingHorizonDays", 56),
            Pick("bufferMinutes", 15),
            slotGranularityMinutes: 30,
            Pick("maxOpenBookingsPerClient", 4),
            clientSelfBookingEnabled: true);

        if (valid)
        {
            result.IsSuccess.ShouldBeTrue();
        }
        else
        {
            result.Error.ShouldBeOfType<ValidationError>().Errors[$"scheduling.{field}"].ShouldContain(SettingsErrors.OutOfRange);
        }
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(10, true)]
    public void SchedulingCreate_BufferMustBeAMultipleOfFive(int buffer, bool valid)
    {
        var result = SchedulingSettings.Create(24, 24, 56, buffer, 30, 4, true);

        result.IsSuccess.ShouldBe(valid);
        if (!valid)
        {
            result.Error.ShouldBeOfType<ValidationError>().Errors["scheduling.bufferMinutes"].ShouldBe([SettingsErrors.BufferNotMultipleOfFive]);
        }
    }

    [Theory]
    [InlineData(15, true)]
    [InlineData(30, true)]
    [InlineData(60, true)]
    [InlineData(20, false)]
    [InlineData(45, false)]
    public void SchedulingCreate_SlotGranularityMustBe15Or30Or60(int granularity, bool valid)
    {
        var result = SchedulingSettings.Create(24, 24, 56, 15, granularity, 4, true);

        result.IsSuccess.ShouldBe(valid);
        if (!valid)
        {
            result.Error.ShouldBeOfType<ValidationError>().Errors["scheduling.slotGranularityMinutes"].ShouldBe([SettingsErrors.SlotGranularityInvalid]);
        }
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(120, true)]
    [InlineData(29, false)]
    [InlineData(121, false)]
    public void PaymentsCreate_CheckoutTimeoutBetween30And120(int minutes, bool valid) =>
        PaymentSettings.Create(onlinePaymentsEnabled: true, minutes).IsSuccess.ShouldBe(valid);

    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(72, true)]
    [InlineData(0, false)]
    [InlineData(73, false)]
    public void NotificationsCreate_ReminderOffOrBetween1And72(int? hours, bool valid) =>
        NotificationSettings.Create(notifyTrainerOnClientBooking: true, hours).IsSuccess.ShouldBe(valid);

    [Fact]
    public void Update_ReplacesAllGroupsAndRaisesChanged()
    {
        var settings = PracticeSettings.CreateDefault(null);
        var practice = PracticeInfo.Create("Studio", "a@b.ch", "Europe/Berlin", "EUR", "en").Value;
        var scheduling = Scheduling(12, 2, 30, 10, 60, 2, clientSelfBookingEnabled: false);
        var payments = PaymentSettings.Create(false, 45).Value;
        var notifications = NotificationSettings.Create(false, 24).Value;

        var result = settings.Update(practice, scheduling, payments, notifications, currencyInUse: false);

        result.IsSuccess.ShouldBeTrue();
        settings.Practice.ShouldBe(practice);
        settings.Scheduling.ShouldBe(scheduling);
        settings.Payments.ShouldBe(payments);
        settings.Notifications.ShouldBe(notifications);
        settings.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<PracticeSettingsChanged>();
    }

    [Fact]
    public void Update_CurrencyInUse_RejectsAChangedCurrencyAndKeepsEverything()
    {
        var settings = PracticeSettings.CreateDefault(null);
        var practice = PracticeInfo.Create("Studio", null, "Europe/Zurich", "EUR", "de").Value;

        var result = settings.Update(practice, SchedulingSettings.Default, PaymentSettings.Default, NotificationSettings.Default, currencyInUse: true);

        result.Error.ShouldBeOfType<ValidationError>().Errors["practice.currency"].ShouldBe([SettingsErrors.CurrencyLocked]);
        settings.Practice.Name.ShouldBe("CoachDili");
        settings.Practice.Currency.ShouldBe("CHF");
        settings.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Update_CurrencyInUse_AllowsOtherChangesWithTheSameCurrency()
    {
        var settings = PracticeSettings.CreateDefault(null);
        var practice = PracticeInfo.Create("Studio", null, "Europe/Zurich", "CHF", "de").Value;

        var result = settings.Update(practice, SchedulingSettings.Default, PaymentSettings.Default, NotificationSettings.Default, currencyInUse: true);

        result.IsSuccess.ShouldBeTrue();
        settings.Practice.Name.ShouldBe("Studio");
    }

    private static SchedulingSettings Scheduling(
        int cancellation, int leadTime, int horizon, int buffer, int granularity, int maxOpen, bool clientSelfBookingEnabled) =>
        SchedulingSettings.Create(cancellation, leadTime, horizon, buffer, granularity, maxOpen, clientSelfBookingEnabled).Value;
}
