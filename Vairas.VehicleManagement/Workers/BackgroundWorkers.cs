namespace Vairas.VehicleManagement.Workers;

public sealed class BackgroundWorkers(
    IServiceScopeFactory scopes,
    IOptions<WorkerOptions> optionsSettings,
    IOptions<SchedulingOptions> schedulingSettings,
    ILogger<BackgroundWorkers> logger
) : BackgroundService
{
    private readonly SchedulingOptions scheduling = schedulingSettings.Value;
    private readonly WorkerOptions options = optionsSettings.Value;
    private static readonly ActivitySource Activity = new(VehicleTelemetry.Name);

    /// <summary>How many due items of each kind one iteration takes.</summary>
    private const int BatchSize = 25;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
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
                    nextHealthLog = DateTimeOffset.UtcNow.AddMinutes(1);
                }

                if (scheduling.Enabled)
                {
                    foreach (var item in await queue.ListDueStateChangesAsync(BatchSize, stoppingToken))
                    {
                        using var trace = Activity.StartActivity("vehicle.saga.step");
                        trace?.SetTag("operation.id", item.ItemId);
                        await scope
                            .ServiceProvider.GetRequiredService<IStateChangeProcessor>()
                            .ProcessAsync(item, stoppingToken);
                    }
                }

                if (options.OutboxEnabled)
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

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }
}
