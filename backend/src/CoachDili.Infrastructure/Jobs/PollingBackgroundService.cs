using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CoachDili.Infrastructure.Jobs;

/// <summary>
/// Runs a scoped <typeparamref name="TProcessor"/> in a loop: immediately again after a full batch, otherwise after
/// <see cref="PollInterval"/>. Survives transient failures (e.g. the database restarting).
/// </summary>
internal abstract class PollingBackgroundService<TProcessor>(IServiceScopeFactory scopeFactory, TimeProvider clock, ILogger logger)
    : BackgroundService
    where TProcessor : IBatchProcessor
{
    protected abstract TimeSpan PollInterval { get; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var claimed = 0;
            var batchSize = int.MaxValue;
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<TProcessor>();
                batchSize = processor.BatchSize;
                claimed = await processor.ProcessOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // The loop must survive transient failures.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                JobsLog.BatchFailed(logger, exception, typeof(TProcessor).Name);
            }

            if (claimed < batchSize)
            {
                try
                {
                    await Task.Delay(PollInterval, clock, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }
    }
}

internal static partial class JobsLog
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Processing a batch of {Processor} failed.")]
    public static partial void BatchFailed(ILogger logger, Exception exception, string processor);
}
