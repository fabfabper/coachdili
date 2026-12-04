using CoachDili.Application.Abstractions.Email;

namespace CoachDili.Application.Clients.InviteClient;

/// <summary>Contains the link data; the template builds the URL to the invitation page.</summary>
public sealed record ClientInvitationEmail(string FirstName, Guid UserId, string Token) : IEmailModel;
