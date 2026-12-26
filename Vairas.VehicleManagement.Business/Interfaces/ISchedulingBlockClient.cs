namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>Vehicle blocks in Scheduling: a blocked vehicle cannot be booked for new lessons.</summary>
public interface ISchedulingBlockClient
{
    /// <summary>False while Scheduling is not connected; state changes are refused then.</summary>
    bool Enabled { get; }

    /// <summary>The outcome Scheduling stored for a block command of this school, or null when it never arrived.</summary>
    Task<BlockResult?> FindOutcomeAsync(Guid schoolId, Guid operationId, CancellationToken ct);
    Task<BlockResult> BlockAsync(Guid schoolId, Guid operationId, Guid vehicleId, CancellationToken ct);

    /// <summary>Releases one block. The reason is one of <see cref="BlockReleaseReasons"/>.</summary>
    Task<BlockResult> ReleaseAsync(
        Guid schoolId,
        Guid blockId,
        Guid owningOperationId,
        Guid releaseOperationId,
        string reason,
        CancellationToken ct
    );
}
