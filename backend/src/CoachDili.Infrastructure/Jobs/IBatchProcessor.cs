namespace CoachDili.Infrastructure.Jobs;

/// <summary>Work that is polled in batches by <see cref="PollingBackgroundService{TProcessor}"/>.</summary>
internal interface IBatchProcessor
{
    int BatchSize { get; }

    /// <summary>Processes one batch of due items and returns how many were claimed.</summary>
    Task<int> ProcessOnceAsync(CancellationToken cancellationToken);
}
