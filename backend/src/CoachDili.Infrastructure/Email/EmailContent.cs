namespace CoachDili.Infrastructure.Email;

/// <summary>A rendered email, ready to be stored in the outbox.</summary>
internal sealed record EmailContent(string Subject, string HtmlBody, string TextBody);

/// <summary>The outbox payload of an email.</summary>
internal sealed record EmailPayload(string To, string Subject, string HtmlBody, string TextBody);
