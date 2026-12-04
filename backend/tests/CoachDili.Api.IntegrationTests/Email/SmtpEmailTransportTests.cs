using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Infrastructure.Email;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Email;

/// <summary>Sends through a real SMTP server (Mailpit, as in local development) and reads the result from its API.</summary>
public sealed class SmtpEmailTransportTests : IAsyncLifetime
{
    private const int _smtpPort = 1025;
    private const int _apiPort = 8025;

    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:latest")
        .WithPortBinding(_smtpPort, assignRandomHostPort: true)
        .WithPortBinding(_apiPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(_apiPort).ForPath("/livez")))
        .Build();

    public async ValueTask InitializeAsync() => await _mailpit.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await _mailpit.DisposeAsync();

    [Fact]
    public async Task SendAsync_DeliversUtf8MultipartEmailFromTheConfiguredSender()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var transport = new SmtpEmailTransport(
            Options.Create(new SmtpOptions { Host = _mailpit.Hostname, Port = _mailpit.GetMappedPublicPort(_smtpPort), UseSsl = false }),
            Options.Create(new EmailOptions { FromAddress = "noreply@coachdili.test", FromName = "Coach Dili" }));

        await transport.SendAsync(
            new EmailPayload("anna@test.local", "Grüezi – Termin bestätigt", "<p>Grüezi <b>Anna</b></p>", "Grüezi Anna"),
            cancellationToken);

        using var api = new HttpClient { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(_apiPort)}") };
        var list = await api.GetFromJsonAsync<JsonElement>("/api/v1/messages", cancellationToken);
        var summary = list.GetProperty("messages").EnumerateArray().Single();
        summary.GetProperty("Subject").GetString().ShouldBe("Grüezi – Termin bestätigt");
        summary.GetProperty("From").GetProperty("Address").GetString().ShouldBe("noreply@coachdili.test");
        summary.GetProperty("From").GetProperty("Name").GetString().ShouldBe("Coach Dili");
        summary.GetProperty("To").EnumerateArray().Single().GetProperty("Address").GetString().ShouldBe("anna@test.local");

        var message = await api.GetFromJsonAsync<JsonElement>($"/api/v1/message/{summary.GetProperty("ID").GetString()}", cancellationToken);
        message.GetProperty("Text").GetString()!.Trim().ShouldBe("Grüezi Anna");
        message.GetProperty("HTML").GetString()!.ShouldContain("<p>Grüezi <b>Anna</b></p>");
    }
}
