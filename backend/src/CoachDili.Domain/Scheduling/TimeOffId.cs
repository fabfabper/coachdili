using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Scheduling;

public readonly record struct TimeOffId(Guid Value) : IStronglyTypedId<TimeOffId>
{
    public static TimeOffId New() => new(Guid.CreateVersion7());

    public static TimeOffId From(Guid value) => new(value);
}
