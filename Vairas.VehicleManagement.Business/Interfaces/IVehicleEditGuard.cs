namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>
/// Decides whether a vehicle may be edited now. Its descriptive fields may change unless a state change is running;
/// its categories and teachers may change only while the vehicle cannot be booked.
/// </summary>
public interface IVehicleEditGuard
{
    /// <summary>
    /// Refuses the edit while a state change of the vehicle is not finished. Reads the database only; call it inside
    /// a transaction.
    /// </summary>
    Task EnsureNoStateChangeInProgressAsync(Vehicle vehicle, CancellationToken ct);

    /// <summary>
    /// Categories and teachers may change only while the vehicle cannot be booked: it is inactive and, if it was ever
    /// active, Scheduling still holds the block of its last deactivation. Scheduling is asked before the writing
    /// transaction, because a database lock is never held during a remote call. Returns the vehicle as it was
    /// verified; opens its own reading transaction.
    /// </summary>
    Task<Vehicle> RequireEditableAsync(Guid schoolId, Guid vehicleId, VehicleActor actor, CancellationToken ct);

    /// <summary>
    /// Repeats the checks inside the writing transaction: the vehicle may have changed while Scheduling was asked.
    /// </summary>
    Task EnsureUnchangedSinceVerifiedAsync(
        Vehicle vehicle,
        Vehicle verified,
        long expectedRevision,
        CancellationToken ct
    );
}
