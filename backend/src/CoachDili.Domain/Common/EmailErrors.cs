using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Common;

public static class EmailErrors
{
    public static readonly Error Required = Error.Validation("Email.Required", "The email address is required.");

    public static readonly Error TooLong =
        Error.Validation("Email.TooLong", $"The email address must not exceed {Email.MaxLength} characters.");

    public static readonly Error Invalid = Error.Validation("Email.Invalid", "The email address is not valid.");
}
