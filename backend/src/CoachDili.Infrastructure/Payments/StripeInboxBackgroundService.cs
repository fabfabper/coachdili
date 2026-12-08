using CoachDili.Infrastructure.Jobs;
using CoachDili.Infrastructure.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Payments;

/// <summary>Runs <see cref="StripeEventProcessor"/> in a loop (same tuning as the outbox).</summary>
internal sealed class StripeInboxBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    IOptions<OutboxOptions> options,
    ILogger<StripeInboxBackgroundService> logger)
    : PollingBackgroundService<StripeEventProcessor>(scopeFactory, clock, logger)
{
    protected override TimeSpan PollInterval => options.Value.PollInterval;
}
