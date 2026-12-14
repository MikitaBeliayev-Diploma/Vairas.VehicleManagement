namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IOutboxDispatcher
{
    /// <summary>Publishes one outbox message. Returns false when there was nothing to do.</summary>
    Task<bool> DispatchAsync(WorkItem item, CancellationToken ct);
}
