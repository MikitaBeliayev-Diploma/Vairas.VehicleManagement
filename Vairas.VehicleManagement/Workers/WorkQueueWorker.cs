namespace Vairas.VehicleManagement.Workers;

/// <summary>Carries out the due steps of vehicle state changes and publishes the due outbox messages.</summary>
public sealed class WorkQueueWorker(
    IServiceScopeFactory scopes,
    IOptions<WorkerOptions> options,
    IOptions<SchedulingOptions> scheduling,
    ILogger<WorkQueueWorker> logger
) : BackgroundService
{
    private static readonly ActivitySource Activities = new(VehicleTelemetry.Name);

    /// <summary>How many due items of each kind one iteration takes.</summary>
    private const int BatchSize = 25;

    private static readonly TimeSpan IterationDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan HealthLogInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        var nextHealthLog = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var queue = scope.ServiceProvider.GetRequiredService<IWorkQueueRepository>();
                var health = await queue.GetHealthAsync(stoppingToken);
                VehicleTelemetry.Update(health);
                if (DateTimeOffset.UtcNow >= nextHealthLog)
                {
                    logger.LogInformation(
                        "Vehicle backlog pending {PendingSagas} recovery {RecoverySagas} outbox {PendingOutbox} oldest {OldestOutboxSeconds} seconds",
                        health.PendingSagas,
                        health.RecoverySagas,
                        health.PendingOutbox,
                        health.OldestOutboxSeconds
                    );
                    nextHealthLog = DateTimeOffset.UtcNow.Add(HealthLogInterval);
                }

                if (scheduling.Value.Enabled)
                {
                    foreach (var item in await queue.ListDueStateChangesAsync(BatchSize, stoppingToken))
                    {
                        using var trace = Activities.StartActivity(TelemetryConstants.SagaStepActivity);
                        trace?.SetTag(TelemetryConstants.OperationIdTag, item.ItemId);
                        await scope
                            .ServiceProvider.GetRequiredService<IStateChangeProcessor>()
                            .ProcessAsync(item, stoppingToken);
                    }
                }

                if (options.Value.OutboxEnabled)
                {
                    foreach (var item in await queue.ListDueOutboxMessagesAsync(BatchSize, stoppingToken))
                    {
                        await scope
                            .ServiceProvider.GetRequiredService<IOutboxDispatcher>()
                            .DispatchAsync(item, stoppingToken);
                    }
                }
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(e, "Vehicle worker iteration failed");
            }

            await Task.Delay(IterationDelay, stoppingToken);
        }
    }
}
