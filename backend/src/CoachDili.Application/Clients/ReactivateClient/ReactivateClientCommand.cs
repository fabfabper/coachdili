using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Clients.ReactivateClient;

public sealed record ReactivateClientCommand(Guid ClientId) : ICommand;
