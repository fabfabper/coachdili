using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Scheduling;

public static class TimeOffErrors
{
    public const string EndNotAfterStart = "TimeOff.EndNotAfterStart";
    public const string ReasonTooLong = "TimeOff.ReasonTooLong";

    public static Error NotFound(Guid id) => Error.NotFound("TimeOff.NotFound", $"Time off '{id}' was not found.");
}
