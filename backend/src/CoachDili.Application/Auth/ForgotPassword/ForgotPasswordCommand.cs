using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Common;

namespace CoachDili.Application.Auth.ForgotPassword;

/// <param name="Language">The UI language of the requester, used for the email; the practice default when unknown.</param>
public sealed record ForgotPasswordCommand(string Email, Language? Language) : ICommand;
