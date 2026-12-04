using CoachDili.Domain.Clients;

namespace CoachDili.Application.Clients.GetClients;

public sealed record ClientListItemDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    ClientStatus Status,
    InvitationStatus InvitationStatus);
