using CoachDili.Infrastructure.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Outbox;

/// <summary>Runs <see cref="OutboxProcessor"/> in a loop.</summary>
internal sealed class OutboxBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    IOptions<OutboxOptions> options,
    ILogger<OutboxBackgroundService> logger)
    : PollingBackgroundService<OutboxProcessor>(scopeFactory, clock, logger)
{
    protected override TimeSpan PollInterval => options.Value.PollInterval;
}
