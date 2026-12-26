namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>
/// Verifies that an inactive vehicle cannot be booked. A deactivation leaves a block in Scheduling, and only that
/// block makes it safe to edit the vehicle or to reactivate it.
/// </summary>
public interface IVehicleBlockVerifier
{
    /// <summary>
    /// The completed deactivation whose block keeps the vehicle unbookable, or null for a vehicle this service
    /// created and never activated. Reads the database only; call it inside a transaction.
    /// </summary>
    Task<StateChangeOperation?> FindBlockingDeactivationAsync(Guid schoolId, Guid vehicleId, CancellationToken ct);

    /// <summary>Asks Scheduling whether the block of the given deactivation is still active.</summary>
    Task RequireActiveBlockAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid owningOperationId,
        Guid? blockId,
        CancellationToken ct
    );
}
