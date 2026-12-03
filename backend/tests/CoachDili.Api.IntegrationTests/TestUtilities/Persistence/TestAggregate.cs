using CoachDili.Domain.Abstractions;

namespace CoachDili.Api.IntegrationTests.TestUtilities.Persistence;

public readonly record struct TestAggregateId(Guid Value) : IStronglyTypedId<TestAggregateId>
{
    public static TestAggregateId New() => new(Guid.CreateVersion7());

    public static TestAggregateId From(Guid value) => new(value);
}

public sealed record TestAggregateCreated(TestAggregateId Id) : IDomainEvent;

public sealed class TestAggregate : AggregateRoot<TestAggregateId>, IAuditable
{
    private TestAggregate(TestAggregateId id, string name)
        : base(id)
    {
        Name = name;
    }

    private TestAggregate()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public TestAggregateId? ParentId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    public static TestAggregate Create(string name, TestAggregateId? parentId = null)
    {
        var aggregate = new TestAggregate(TestAggregateId.New(), name) { ParentId = parentId };
        aggregate.Raise(new TestAggregateCreated(aggregate.Id));
        return aggregate;
    }

    public static TestAggregate CreateWithoutEvents(string name) => new(TestAggregateId.New(), name);

    public void Rename(string name) => Name = name;
}
