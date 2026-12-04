using CoachDili.Application.Abstractions.Email;

namespace CoachDili.Application.Auth.ForgotPassword;

/// <summary>Contains the link data; the template builds the URL to the reset page.</summary>
public sealed record PasswordResetEmail(string Email, string Token) : IEmailModel;
