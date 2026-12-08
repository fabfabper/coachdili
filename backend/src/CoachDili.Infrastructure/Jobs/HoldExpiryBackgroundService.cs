using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoachDili.Infrastructure.Jobs;

/// <summary>Runs <see cref="HoldExpiryJob"/> every minute.</summary>
internal sealed class HoldExpiryBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    ILogger<HoldExpiryBackgroundService> logger)
    : PollingBackgroundService<HoldExpiryJob>(scopeFactory, clock, logger)
{
    protected override TimeSpan PollInterval => TimeSpan.FromMinutes(1);
}
