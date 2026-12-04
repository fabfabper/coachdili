using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Outbox;

/// <summary>Runs <see cref="OutboxProcessor"/> in a loop: immediately again after a full batch, otherwise after the poll interval.</summary>
internal sealed partial class OutboxBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    IOptions<OutboxOptions> options,
    ILogger<OutboxBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var claimed = 0;
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                claimed = await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // The loop must survive transient failures (e.g. the database restarting).
            catch (Exception exception)
#pragma warning restore CA1031
            {
                LogBatchFailed(logger, exception);
            }

            if (claimed < options.Value.BatchSize)
            {
                try
                {
                    await Task.Delay(options.Value.PollInterval, clock, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Processing the outbox failed.")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception);
}
