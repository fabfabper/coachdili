using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Scheduling;

public readonly record struct WeeklyAvailabilityId(Guid Value) : IStronglyTypedId<WeeklyAvailabilityId>
{
    /// <summary>The ID of the only availability row.</summary>
    public static readonly WeeklyAvailabilityId Singleton = new(new Guid("0193a6c4-5e77-7000-8000-000000000002"));

    public static WeeklyAvailabilityId New() => new(Guid.CreateVersion7());

    public static WeeklyAvailabilityId From(Guid value) => new(value);
}
