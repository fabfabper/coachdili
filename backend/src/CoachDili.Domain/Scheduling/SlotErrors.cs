namespace CoachDili.Domain.Scheduling;

public static class SlotErrors
{
    /// <summary>Longest range (days, inclusive) a slot query may cover (docs/api.md §4).</summary>
    public const int MaxRangeDays = 62;

    public const string DateRangeInvalid = "Slots.DateRangeInvalid";
    public const string DateRangeTooLong = "Slots.DateRangeTooLong";
    public const string ProductRequired = "Slots.ProductRequired";
}
