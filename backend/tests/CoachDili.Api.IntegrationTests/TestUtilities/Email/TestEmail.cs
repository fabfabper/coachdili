using CoachDili.Application.Abstractions.Email;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Email;

namespace CoachDili.Api.IntegrationTests.TestUtilities.Email;

public sealed record TestEmail(string Name) : IEmailModel;

internal sealed class TestEmailTemplate : IEmailTemplate<TestEmail>
{
    public EmailContent Render(TestEmail model, Language language) => language switch
    {
        Language.En => EmailLayout.Compose(language, "Hello", [$"Hello {model.Name}"]),
        _ => EmailLayout.Compose(language, "Grüezi", [$"Grüezi {model.Name}"]),
    };
}

/// <summary>Records sent emails; <see cref="OnSend"/> can throw or run code while a message is being sent.</summary>
internal sealed class FakeEmailTransport : IEmailTransport
{
    public List<EmailPayload> Sent { get; } = [];

    public Func<EmailPayload, Task>? OnSend { get; set; }

    public async Task SendAsync(EmailPayload email, CancellationToken cancellationToken)
    {
        if (OnSend is not null)
        {
            await OnSend(email);
        }

        Sent.Add(email);
    }
}
