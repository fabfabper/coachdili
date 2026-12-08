namespace CoachDili.Domain.Scheduling;

public static class AvailabilityErrors
{
    public const string RulesRequired = "Availability.RulesRequired";
    public const string TooManyRules = "Availability.TooManyRules";
    public const string DayOfWeekInvalid = "Availability.DayOfWeekInvalid";
    public const string TimeInvalid = "Availability.TimeInvalid";
    public const string EndNotAfterStart = "Availability.EndNotAfterStart";
    public const string Overlap = "Availability.Overlap";
}
