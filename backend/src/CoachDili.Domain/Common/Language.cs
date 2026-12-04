namespace CoachDili.Domain.Common;

/// <summary>UI and email languages. German is the default.</summary>
public enum Language
{
    De,
    En,
}

public static class LanguageCodes
{
    /// <summary>The ISO 639-1 code used in URLs, HTML and the frontend (<c>de</c>, <c>en</c>).</summary>
    public static string ToCode(this Language language) => language switch
    {
        Language.En => "en",
        _ => "de",
    };

    /// <summary>Parses <c>de</c>/<c>en</c> (case-insensitive); null for anything else.</summary>
    public static Language? FromCode(string? code) => code?.Trim().ToLowerInvariant() switch
    {
        "de" => Language.De,
        "en" => Language.En,
        _ => null,
    };
}
