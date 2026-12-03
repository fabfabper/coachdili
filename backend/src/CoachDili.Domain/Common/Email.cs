using System.Text.RegularExpressions;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Domain.Common;

/// <summary>An email address, normalized to lower case because uniqueness is case-insensitive.</summary>
public sealed partial record Email
{
    public const int MaxLength = 256;

    private Email(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<Email> Create(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();

        if (string.IsNullOrEmpty(normalized))
        {
            return EmailErrors.Required;
        }

        if (normalized.Length > MaxLength)
        {
            return EmailErrors.TooLong;
        }

        if (!EmailPattern().IsMatch(normalized))
        {
            return EmailErrors.Invalid;
        }

        return new Email(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();
}
