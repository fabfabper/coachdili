using System.ComponentModel.DataAnnotations;

namespace CoachDili.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    [Required]
    [EmailAddress]
    public string FromAddress { get; set; } = string.Empty;

    [Required]
    public string FromName { get; set; } = "CoachDili";
}

/// <summary>Where users reach the app (the SPA). Used for links in emails and, later, Stripe return URLs.</summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>An absolute URL for a SPA route, e.g. <c>/reset-password</c> with its query string.</summary>
    public Uri BuildUrl(string pathAndQuery) => new(new Uri(BaseUrl.TrimEnd('/') + "/"), pathAndQuery.TrimStart('/'));
}

/// <summary>SMTP server. The password is a secret: user-secrets locally, Key Vault / env vars in production.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    [Required]
    public string Host { get; set; } = string.Empty;

    [Range(1, 65_535)]
    public int Port { get; set; } = 587;

    /// <summary>STARTTLS. Only disable for a local catcher such as Mailpit.</summary>
    public bool UseSsl { get; set; } = true;

    public string? UserName { get; set; }

    public string? Password { get; set; }
}
