namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IStateChangeProcessor
{
    Task<bool> ProcessAsync(WorkItem item, CancellationToken ct);
}
