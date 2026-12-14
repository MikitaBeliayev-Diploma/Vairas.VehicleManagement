namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IVehicleStore
{
    Task<IVehicleSession> OpenAsync(Guid schoolId, bool write, CancellationToken ct);
    Task<IReadOnlyList<WorkItem>> DueAsync(bool outbox, int take, CancellationToken ct);
    Task<WorkHealth> HealthAsync(CancellationToken ct);
}
