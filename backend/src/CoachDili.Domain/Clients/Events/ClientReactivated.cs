using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Clients.Events;

public sealed record ClientReactivated(ClientId ClientId, Guid? UserId) : IDomainEvent;
