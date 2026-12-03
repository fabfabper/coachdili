using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Tests.Abstractions;

internal readonly record struct TestId(Guid Value) : IStronglyTypedId<TestId>
{
    public static TestId New() => new(Guid.CreateVersion7());

    public static TestId From(Guid value) => new(value);
}
