using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Auth.ChangePassword;

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : ICommand;
