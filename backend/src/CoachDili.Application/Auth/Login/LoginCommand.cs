using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Auth.Login;

public sealed record LoginCommand(string Email, string Password, bool RememberMe) : ICommand;
