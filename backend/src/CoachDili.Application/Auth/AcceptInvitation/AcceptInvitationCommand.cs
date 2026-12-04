using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Auth.AcceptInvitation;

/// <summary>Sets the first password of an invited client and signs them in.</summary>
public sealed record AcceptInvitationCommand(Guid UserId, string Token, string Password) : ICommand;
