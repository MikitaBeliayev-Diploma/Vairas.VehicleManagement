namespace Vairas.VehicleManagement.Business.Services;

public sealed class VehicleBlockVerifier(
    IStateChangeOperationRepository stateChanges,
    IVehicleOperationRepository operations,
    ISchedulingBlockClient scheduling
) : IVehicleBlockVerifier
{
    public async Task<StateChangeOperation?> FindBlockingDeactivationAsync(
        Guid schoolId,
        Guid vehicleId,
        CancellationToken ct
    )
    {
        var last = await stateChanges.FindLastCompletedAsync(schoolId, vehicleId, ct);
        if (last is null)
        {
            // Without any state change the vehicle is safe only if this service created it: an imported row might
            // have been bookable before.
            if (!await operations.HasCreationRecordAsync(schoolId, vehicleId, ct))
            {
                throw new ServiceUnavailableException(ErrorMessages.VehicleOriginNotVerified);
            }

            return null;
        }

        if (last.OperationType != StateChangeType.Deactivate || last.BlockId is null)
        {
            throw new ServiceUnavailableException(ErrorMessages.BlockNotVerified);
        }

        return last;
    }

    public async Task RequireActiveBlockAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid owningOperationId,
        Guid? blockId,
        CancellationToken ct
    )
    {
        var block = await scheduling.FindOutcomeAsync(schoolId, owningOperationId, ct);
        if (
            block?.Status != BlockStatuses.Active
            || block.OperationId != owningOperationId
            || block.VehicleId != vehicleId
            || block.BlockId != blockId
        )
        {
            throw new ServiceUnavailableException(ErrorMessages.BlockNotVerified);
        }
    }
}
