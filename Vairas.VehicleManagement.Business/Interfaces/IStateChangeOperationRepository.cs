namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>Deactivations and reactivations of vehicles, finished and unfinished.</summary>
public interface IStateChangeOperationRepository
{
    Task<StateChangeOperation?> FindAsync(Guid schoolId, Guid operationId, CancellationToken ct);
    Task<StateChangeOperation?> FindForVehicleAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid operationId,
        CancellationToken ct
    );

    /// <summary>True while a state change of the vehicle is neither completed nor rejected.</summary>
    Task<bool> HasUnfinishedAsync(Guid schoolId, Guid vehicleId, CancellationToken ct);

    /// <summary>The most recent completed state change of the vehicle.</summary>
    Task<StateChangeOperation?> FindLastCompletedAsync(Guid schoolId, Guid vehicleId, CancellationToken ct);
    void Add(StateChangeOperation operation);
}
