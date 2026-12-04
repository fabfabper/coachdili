using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Clients.UpdateClient;

/// <summary>Full replacement of the client's master data.</summary>
public sealed record UpdateClientCommand(
    Guid ClientId,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    DateOnly? DateOfBirth,
    string PreferredLanguage,
    string? TrainerNotes) : ICommand;
