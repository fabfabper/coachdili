namespace CoachDili.Domain.Abstractions;

public static class CommonErrors
{
    public static readonly Error ConcurrencyConflict = Error.Conflict(
        "Common.ConcurrencyConflict",
        "The resource was changed by someone else. Reload and try again.");
}
