namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>What the background worker has to do, across all schools.</summary>
public interface IWorkQueueRepository
{
    Task<IReadOnlyList<WorkItem>> ListDueStateChangesAsync(int take, CancellationToken ct);
    Task<IReadOnlyList<WorkItem>> ListDueOutboxMessagesAsync(int take, CancellationToken ct);
    Task<WorkHealth> GetHealthAsync(CancellationToken ct);
}
