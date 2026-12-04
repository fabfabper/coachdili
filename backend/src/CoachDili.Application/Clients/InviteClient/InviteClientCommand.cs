using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Clients.InviteClient;

/// <summary>Sends (or re-sends) the invitation email; earlier invitation links stop working.</summary>
public sealed record InviteClientCommand(Guid ClientId) : ICommand;
