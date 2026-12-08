namespace CoachDili.Domain.Orders;

public enum OrderPurpose
{
    /// <summary>Package or single session to use later.</summary>
    BuyProduct,

    /// <summary>Single session for a specific slot (M4-6).</summary>
    BookAndPay,
}
