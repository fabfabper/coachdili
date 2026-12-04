using System.Text.RegularExpressions;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Clients.Events;
using CoachDili.Domain.Common;

namespace CoachDili.Domain.Clients;

/// <summary>A person training with the trainer (docs/domain.md §4.1). Clients are archived, never deleted.</summary>
public sealed partial class Client : AggregateRoot<ClientId>, IAuditable
{
    public const int NameMaxLength = 100;
    public const int PhoneMaxLength = 32;
    public const int TrainerNotesMaxLength = 4000;

    private static readonly DateOnly _earliestDateOfBirth = new(1900, 1, 1);

    private Client(ClientId id)
        : base(id)
    {
    }

    private Client()
    {
    }

    public string FirstName { get; private set; } = null!;

    public string LastName { get; private set; } = null!;

    /// <summary>Normalized (lower case), so uniqueness is case-insensitive.</summary>
    public string Email { get; private set; } = null!;

    public string? Phone { get; private set; }

    public DateOnly? DateOfBirth { get; private set; }

    public Language PreferredLanguage { get; private set; }

    /// <summary>Sensitive (may contain health info): trainer-only, never logged, never sent to clients or Stripe.</summary>
    public string? TrainerNotes { get; private set; }

    /// <summary>The Identity user, created when the client is first invited.</summary>
    public Guid? UserId { get; private set; }

    public InvitationStatus InvitationStatus { get; private set; }

    /// <summary>When the latest invitation was sent.</summary>
    public DateTimeOffset? InvitedAt { get; private set; }

    public ClientStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    public bool IsArchived => Status == ClientStatus.Archived;

    /// <param name="today">The current date in the practice time zone (date of birth must not be in the future).</param>
    public static Result<Client> Create(
        string? firstName,
        string? lastName,
        string? email,
        string? phone,
        DateOnly? dateOfBirth,
        Language preferredLanguage,
        string? trainerNotes,
        DateOnly today)
    {
        var details = Details.Create(firstName, lastName, email, phone, dateOfBirth, trainerNotes, today);
        if (details.IsFailure)
        {
            return details.Error;
        }

        var client = new Client(ClientId.New())
        {
            PreferredLanguage = preferredLanguage,
            Status = ClientStatus.Active,
            InvitationStatus = InvitationStatus.NotInvited,
        };
        client.Apply(details.Value);
        return client;
    }

    /// <summary>Trainer edit of all master data.</summary>
    public Result Update(
        string? firstName,
        string? lastName,
        string? email,
        string? phone,
        DateOnly? dateOfBirth,
        Language preferredLanguage,
        string? trainerNotes,
        DateOnly today)
    {
        var details = Details.Create(firstName, lastName, email, phone, dateOfBirth, trainerNotes, today);
        if (details.IsFailure)
        {
            return details.Error;
        }

        Apply(details.Value);
        PreferredLanguage = preferredLanguage;
        return Result.Success();
    }

    /// <summary>Self-service profile change by the client (only contact preferences).</summary>
    public Result UpdateProfile(string? phone, Language preferredLanguage)
    {
        var normalizedPhone = NormalizePhone(phone);
        if (normalizedPhone.IsFailure)
        {
            return new FieldErrors().Add("phone", ClientErrors.PhoneInvalid).ToError();
        }

        Phone = normalizedPhone.Value;
        PreferredLanguage = preferredLanguage;
        return Result.Success();
    }

    public Result Archive()
    {
        if (IsArchived)
        {
            return ClientErrors.AlreadyArchived;
        }

        Status = ClientStatus.Archived;
        Raise(new ClientArchived(Id, UserId));
        return Result.Success();
    }

    public Result Reactivate()
    {
        if (!IsArchived)
        {
            return ClientErrors.NotArchived;
        }

        Status = ClientStatus.Active;
        Raise(new ClientReactivated(Id, UserId));
        return Result.Success();
    }

    /// <summary>Whether an invitation may be sent now (checked before the login is created).</summary>
    public Result CanBeInvited()
    {
        if (IsArchived)
        {
            return ClientErrors.Archived;
        }

        return InvitationStatus == InvitationStatus.Accepted ? ClientErrors.InvitationAlreadyAccepted : Result.Success();
    }

    /// <summary>Records a (re-)invitation for the login <paramref name="userId"/>.</summary>
    public Result Invite(Guid userId, DateTimeOffset now)
    {
        var allowed = CanBeInvited();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        if (UserId is { } existing && existing != userId)
        {
            return ClientErrors.AlreadyLinkedToAnotherUser;
        }

        UserId = userId;
        InvitationStatus = InvitationStatus.Pending;
        InvitedAt = now;
        return Result.Success();
    }

    public Result AcceptInvitation()
    {
        if (IsArchived)
        {
            return ClientErrors.Archived;
        }

        if (InvitationStatus != InvitationStatus.Pending)
        {
            return ClientErrors.InvitationNotPending;
        }

        InvitationStatus = InvitationStatus.Accepted;
        return Result.Success();
    }

    private static Result<string?> NormalizePhone(string? phone)
    {
        var trimmed = phone?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return Result.Success<string?>(null);
        }

        var digits = trimmed.Count(char.IsAsciiDigit);
        return trimmed.Length <= PhoneMaxLength && PhonePattern().IsMatch(trimmed) && digits is >= 5 and <= 15
            ? trimmed
            : Error.Validation(ClientErrors.PhoneInvalid, "The phone number is not valid.");
    }

    private void Apply(Details details)
    {
        FirstName = details.FirstName;
        LastName = details.LastName;
        Email = details.Email;
        Phone = details.Phone;
        DateOfBirth = details.DateOfBirth;
        TrainerNotes = details.TrainerNotes;
    }

    // Lenient: E.164 (+41791234567) as well as common formats (079 123 45 67, +41 (0)79-123/45 67).
    [GeneratedRegex(@"^\+?[0-9][0-9 ()\-/]*$", RegexOptions.CultureInvariant)]
    private static partial Regex PhonePattern();

    private sealed record Details(
        string FirstName,
        string LastName,
        string Email,
        string? Phone,
        DateOnly? DateOfBirth,
        string? TrainerNotes)
    {
        public static Result<Details> Create(
            string? firstName,
            string? lastName,
            string? email,
            string? phone,
            DateOnly? dateOfBirth,
            string? trainerNotes,
            DateOnly today)
        {
            var errors = new FieldErrors();

            var first = firstName?.Trim() ?? string.Empty;
            errors.Require(first.Length > 0, "firstName", ClientErrors.FirstNameRequired)
                .Require(first.Length <= NameMaxLength, "firstName", ClientErrors.FirstNameTooLong);

            var last = lastName?.Trim() ?? string.Empty;
            errors.Require(last.Length > 0, "lastName", ClientErrors.LastNameRequired)
                .Require(last.Length <= NameMaxLength, "lastName", ClientErrors.LastNameTooLong);

            var emailResult = Common.Email.Create(email);
            if (emailResult.IsFailure)
            {
                errors.Add("email", emailResult.Error.Code);
            }

            var phoneResult = NormalizePhone(phone);
            errors.Require(phoneResult.IsSuccess, "phone", ClientErrors.PhoneInvalid);

            errors.Require(
                dateOfBirth is null || (dateOfBirth >= _earliestDateOfBirth && dateOfBirth <= today),
                "dateOfBirth",
                ClientErrors.DateOfBirthInvalid);

            var notes = string.IsNullOrWhiteSpace(trainerNotes) ? null : trainerNotes.Trim();
            errors.Require(notes is null || notes.Length <= TrainerNotesMaxLength, "trainerNotes", ClientErrors.TrainerNotesTooLong);

            return errors.HasErrors
                ? errors.ToError()
                : new Details(first, last, emailResult.Value.Value, phoneResult.Value, dateOfBirth, notes);
        }
    }
}
