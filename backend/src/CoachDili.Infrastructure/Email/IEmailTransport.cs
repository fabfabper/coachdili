namespace CoachDili.Infrastructure.Email;

/// <summary>Delivers a rendered email. Only the outbox processor uses it.</summary>
internal interface IEmailTransport
{
    Task SendAsync(EmailPayload email, CancellationToken cancellationToken);
}
