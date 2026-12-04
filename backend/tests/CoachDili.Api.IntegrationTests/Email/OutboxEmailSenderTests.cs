using System.Text.Json;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Api.IntegrationTests.TestUtilities.Email;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Outbox;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Email;

public sealed class OutboxEmailSenderTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    [Theory]
    [InlineData(Language.De, "Grüezi", "Grüezi Anna")]
    [InlineData(Language.En, "Hello", "Hello Anna")]
    public async Task Enqueue_StoresTheEmailRenderedInTheRequestedLanguageWithTheNextSave(Language language, string subject, string text)
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<IEmailSender>().Enqueue("anna@test.local", language, new TestEmail("Anna"));
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync(CancellationToken);
        }

        await using var verify = Factory.Services.CreateAsyncScope();
        var message = await verify.ServiceProvider.GetRequiredService<AppDbContext>().OutboxMessages.SingleAsync(CancellationToken);
        message.Type.ShouldBe(OutboxMessageTypes.Email);
        message.ProcessedAt.ShouldBeNull();
        var payload = JsonSerializer.Deserialize<EmailPayload>(message.Payload).ShouldNotBeNull();
        payload.To.ShouldBe("anna@test.local");
        payload.Subject.ShouldBe(subject);
        payload.TextBody.ShouldStartWith(text);
        payload.HtmlBody.ShouldContain(text);
    }
}
