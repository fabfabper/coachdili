using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Auth.ResetPassword;

public sealed record ResetPasswordCommand(string Email, string Token, string NewPassword) : ICommand;
