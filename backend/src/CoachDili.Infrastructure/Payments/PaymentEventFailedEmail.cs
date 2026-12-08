using CoachDili.Application.Abstractions.Email;

namespace CoachDili.Infrastructure.Payments;

/// <summary>Alerts the trainer that a Stripe event could not be processed and needs a look (e.g. amount mismatch).</summary>
internal sealed record PaymentEventFailedEmail(string EventId, string EventType, string Error) : IEmailModel;
