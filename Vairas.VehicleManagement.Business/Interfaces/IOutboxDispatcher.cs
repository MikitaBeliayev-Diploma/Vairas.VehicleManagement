namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IOutboxDispatcher
{
    Task<bool> DispatchAsync(WorkItem item, CancellationToken ct);
}
