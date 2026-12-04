using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Clients;

public static class ClientErrors
{
    public const string FirstNameRequired = "Clients.FirstNameRequired";
    public const string FirstNameTooLong = "Clients.FirstNameTooLong";
    public const string LastNameRequired = "Clients.LastNameRequired";
    public const string LastNameTooLong = "Clients.LastNameTooLong";
    public const string PhoneInvalid = "Clients.PhoneInvalid";
    public const string DateOfBirthInvalid = "Clients.DateOfBirthInvalid";
    public const string TrainerNotesTooLong = "Clients.TrainerNotesTooLong";

    public static readonly Error EmailAlreadyInUse =
        Error.Conflict("Clients.EmailAlreadyInUse", "Another client already uses this email address.");

    public static readonly Error AlreadyArchived = Error.Conflict("Clients.AlreadyArchived", "The client is already archived.");

    public static readonly Error NotArchived = Error.Conflict("Clients.NotArchived", "The client is not archived.");

    public static readonly Error Archived = Error.Conflict("Clients.Archived", "The client is archived.");

    public static readonly Error AlreadyLinkedToAnotherUser =
        Error.Conflict("Clients.AlreadyLinkedToAnotherUser", "The client is already linked to another user account.");

    public static readonly Error InvitationAlreadyAccepted =
        Error.Conflict("Clients.InvitationAlreadyAccepted", "The client has already accepted an invitation and can log in.");

    public static readonly Error InvitationNotPending =
        Error.Conflict("Clients.InvitationNotPending", "The client has no pending invitation.");

    public static readonly Error EmailUsedByAnotherAccount =
        Error.Conflict("Clients.EmailUsedByAnotherAccount", "Another user account already uses this email address.");

    public static Error NotFound(Guid id) => Error.NotFound("Clients.NotFound", $"Client '{id}' was not found.");
}
