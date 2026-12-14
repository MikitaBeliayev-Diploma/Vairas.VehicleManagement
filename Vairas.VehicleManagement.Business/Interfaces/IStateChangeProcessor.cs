namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IStateChangeProcessor
{
    /// <summary>Carries out the next step of one state change. Returns false when there was nothing to do.</summary>
    Task<bool> ProcessAsync(WorkItem item, CancellationToken ct);
}
