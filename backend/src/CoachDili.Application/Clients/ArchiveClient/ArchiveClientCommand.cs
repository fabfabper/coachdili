using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Clients.ArchiveClient;

public sealed record ArchiveClientCommand(Guid ClientId) : ICommand;
