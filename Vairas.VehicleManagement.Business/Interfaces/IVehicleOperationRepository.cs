namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>The journal of the commands that changed a vehicle.</summary>
public interface IVehicleOperationRepository
{
    /// <summary>True when the journal shows that the vehicle was created by this service.</summary>
    Task<bool> HasCreationRecordAsync(Guid schoolId, Guid vehicleId, CancellationToken ct);
    void Add(VehicleOperation operation);
}
