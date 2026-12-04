using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Clients.CreateClient;

/// <param name="PreferredLanguage"><c>de</c>/<c>en</c>; null = the practice default language.</param>
public sealed record CreateClientCommand(
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    DateOnly? DateOfBirth,
    string? PreferredLanguage,
    string? TrainerNotes) : ICommand<Guid>;
