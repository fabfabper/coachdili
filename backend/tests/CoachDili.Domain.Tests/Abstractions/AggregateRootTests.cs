using CoachDili.Domain.Abstractions;
using Shouldly;

namespace CoachDili.Domain.Tests.Abstractions;

public sealed class AggregateRootTests
{
    [Fact]
    public void Raise_AddsDomainEventsInOrder()
    {
        var aggregate = new TestAggregate(TestId.New());

        aggregate.DoSomething();
        aggregate.DoSomething();

        aggregate.DomainEvents.Count.ShouldBe(2);
        aggregate.DomainEvents.ShouldAllBe(e => e is SomethingHappened);
    }

    [Fact]
    public void ClearDomainEvents_RemovesAllEvents()
    {
        var aggregate = new TestAggregate(TestId.New());
        aggregate.DoSomething();

        aggregate.ClearDomainEvents();

        aggregate.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Constructor_SetsId()
    {
        var id = TestId.New();

        var aggregate = new TestAggregate(id);

        aggregate.Id.ShouldBe(id);
    }

    private sealed record SomethingHappened(TestId Id) : IDomainEvent;

    private sealed class TestAggregate(TestId id) : AggregateRoot<TestId>(id)
    {
        public void DoSomething() => Raise(new SomethingHappened(Id));
    }
}
