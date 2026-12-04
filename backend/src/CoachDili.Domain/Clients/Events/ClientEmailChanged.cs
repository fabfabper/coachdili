using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Clients.Events;

/// <summary>Raised when the email changes; the login email (if any) must follow.</summary>
public sealed record ClientEmailChanged(ClientId ClientId, Guid? UserId) : IDomainEvent;
