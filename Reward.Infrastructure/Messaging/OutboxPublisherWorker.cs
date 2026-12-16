using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Reward.Infrastructure.Messaging;

/// <summary>Continuously drains committed outbox messages to RabbitMQ.</summary>
public sealed class OutboxPublisherWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxPublisherWorker> logger
) : BackgroundService
{
    /// <summary>
    /// Backlog KPIs are refreshed on a clock, not only when the queue is empty: a long drain or
    /// a broker outage is exactly when the backlog must be visible.
    /// </summary>
    private static readonly TimeSpan BacklogRefreshInterval = TimeSpan.FromSeconds(5);

    private long _lastBacklogRefresh;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Poll until host shutdown, draining bursts without an artificial delay between rows.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                bool dispatched;
                do
                {
                    await RefreshBacklogIfDueAsync(stoppingToken);

                    // Give each row a fresh DbContext after its transaction completes.
                    await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                    OutboxDispatcher dispatcher =
                        scope.ServiceProvider.GetRequiredService<OutboxDispatcher>();
                    dispatched = await dispatcher.DispatchNextAsync(stoppingToken);
                } while (dispatched && !stoppingToken.IsCancellationRequested);

                await RefreshBacklogIfDueAsync(stoppingToken);

                // Avoid a busy loop while no committed work is available.
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Host shutdown is the normal terminal condition for this worker.
            }
            catch (Exception exception)
            {
                // Keep infrastructure diagnostics local when RabbitMQ itself is unavailable.
                logger.LogError(exception, "Failed to publish a reward outbox message");
                await RefreshBacklogIfDueAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task RefreshBacklogIfDueAsync(CancellationToken stoppingToken)
    {
        if (
            _lastBacklogRefresh != 0
            && Stopwatch.GetElapsedTime(_lastBacklogRefresh) < BacklogRefreshInterval
        )
        {
            return;
        }

        _lastBacklogRefresh = Stopwatch.GetTimestamp();
        try
        {
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            await scope
                .ServiceProvider.GetRequiredService<OutboxDispatcher>()
                .RefreshBacklogAsync(stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed KPI refresh must never stop publication.
            logger.LogWarning(exception, "Failed to refresh the outbox backlog metrics");
        }
    }
}
