using CoachDili.Domain.Common;

namespace CoachDili.Application.Abstractions.Email;

public interface IEmailSender
{
    /// <summary>
    /// Renders the email in <paramref name="language"/> and adds it to the outbox. It is stored with the next
    /// <c>SaveChangesAsync</c> (for commands: by the TransactionDecorator) and delivered afterwards by a
    /// background processor, so it is only sent if the surrounding changes are committed.
    /// </summary>
    void Enqueue<TModel>(string to, Language language, TModel model)
        where TModel : IEmailModel;
}
