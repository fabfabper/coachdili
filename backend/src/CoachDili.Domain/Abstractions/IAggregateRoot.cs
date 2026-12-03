namespace CoachDili.Domain.Abstractions;

/// <summary>Non-generic view on aggregates, used to collect and dispatch domain events after saving.</summary>
public interface IAggregateRoot
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
