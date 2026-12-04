using CoachDili.Application.Abstractions.Email;
using CoachDili.Domain.Common;

namespace CoachDili.Infrastructure.Email;

/// <summary>Renders one kind of email in German and English. Implementations are registered automatically.</summary>
internal interface IEmailTemplate<in TModel>
    where TModel : IEmailModel
{
    EmailContent Render(TModel model, Language language);
}
