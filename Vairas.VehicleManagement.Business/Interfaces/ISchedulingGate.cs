namespace Vairas.VehicleManagement.Business.Interfaces;

public interface ISchedulingGate
{
    bool Enabled { get; }

    /// <summary>The durable outcome Scheduling stored for a block command of this school, or null when it never arrived.</summary>
    Task<BlockResult?> OutcomeAsync(Guid school, Guid operation, CancellationToken ct);
    Task<BlockResult> BlockAsync(Guid school, Guid operation, Guid vehicle, CancellationToken ct);

    /// <summary>Releases one block. <paramref name="reason"/> is "Reactivated" or "CompensateFailedTransition".</summary>
    Task<BlockResult> ReleaseAsync(
        Guid school,
        Guid block,
        Guid owningOperation,
        Guid releaseOperation,
        string reason,
        CancellationToken ct
    );
}
