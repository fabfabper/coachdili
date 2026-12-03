using System.Diagnostics.CodeAnalysis;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Abstractions.Messaging;

[SuppressMessage("Naming", "CA1711", Justification = "Established name from docs/architecture.md, not a .NET event handler delegate.")]
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task Handle(TEvent domainEvent, CancellationToken cancellationToken);
}
