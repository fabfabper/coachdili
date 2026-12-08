namespace CoachDili.Domain.Orders;

public enum OrderPurpose
{
    /// <summary>Package or single session to use later.</summary>
    BuyProduct,

    /// <summary>Single session for a specific slot (book &amp; pay); the slot is held by a pending payment appointment.</summary>
    BookAndPay,
}
