using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Settings;

public sealed record PaymentSettings
{
    private PaymentSettings(bool onlinePaymentsEnabled, int checkoutTimeoutMinutes)
    {
        OnlinePaymentsEnabled = onlinePaymentsEnabled;
        CheckoutTimeoutMinutes = checkoutTimeoutMinutes;
    }

    public bool OnlinePaymentsEnabled { get; }

    /// <summary>How long a Stripe Checkout session (and a slot hold) stays open. Stripe's minimum is 30 minutes.</summary>
    public int CheckoutTimeoutMinutes { get; }

    public static PaymentSettings Default { get; } = new(true, 30);

    public static Result<PaymentSettings> Create(bool onlinePaymentsEnabled, int checkoutTimeoutMinutes)
    {
        var errors = new FieldErrors("payments")
            .Require(checkoutTimeoutMinutes is >= 30 and <= 120, "checkoutTimeoutMinutes", SettingsErrors.OutOfRange);

        return errors.HasErrors ? errors.ToError() : new PaymentSettings(onlinePaymentsEnabled, checkoutTimeoutMinutes);
    }
}
