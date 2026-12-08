using CoachDili.Application.Common;
using CoachDili.Domain.Clients;

namespace CoachDili.Application.Clients.GetClientById;

/// <summary>Trainer view of a client, including the sensitive <see cref="TrainerNotes"/>.</summary>
/// <param name="PreferredLanguage"><c>de</c> or <c>en</c>.</param>
/// <param name="InvitedAt">When the latest invitation was sent.</param>
/// <param name="OutstandingAmount">Sum over the client's ClientPackages that are not cancelled; negative = overpaid.</param>
public sealed record ClientDetailsDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    DateOnly? DateOfBirth,
    string PreferredLanguage,
    string? TrainerNotes,
    ClientStatus Status,
    InvitationStatus InvitationStatus,
    DateTimeOffset? InvitedAt,
    DateTimeOffset CreatedAt,
    MoneyDto OutstandingAmount);
