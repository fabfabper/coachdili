using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Abstractions.Messaging;

public interface IDomainEventDispatcher
{
    /// <summary>Invokes all <see cref="IDomainEventHandler{TEvent}"/>s for each event, in order.</summary>
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken);
}
