using System.Text.Json;
using CoachDili.Application.Abstractions.Email;
using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Outbox;
using CoachDili.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace CoachDili.Infrastructure.Email;

internal sealed class OutboxEmailSender(AppDbContext dbContext, IServiceProvider services, TimeProvider clock) : IEmailSender
{
    public void Enqueue<TModel>(string to, Language language, TModel model)
        where TModel : IEmailModel
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(to);

        var content = services.GetRequiredService<IEmailTemplate<TModel>>().Render(model, language);
        var payload = new EmailPayload(to, content.Subject, content.HtmlBody, content.TextBody);

        dbContext.OutboxMessages.Add(OutboxMessage.Create(OutboxMessageTypes.Email, JsonSerializer.Serialize(payload), clock.GetUtcNow()));
    }
}
