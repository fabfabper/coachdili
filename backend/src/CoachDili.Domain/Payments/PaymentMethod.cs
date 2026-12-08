namespace CoachDili.Domain.Payments;

/// <summary><see cref="Twint"/> and <see cref="Card"/> mean paid on site, outside Stripe.</summary>
public enum PaymentMethod
{
    Stripe,
    Cash,
    BankTransfer,
    Twint,
    Card,
    Other,
}
