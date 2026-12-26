namespace Vairas.VehicleManagement.Business.Services;

public sealed class VehicleEditGuard(
    IUnitOfWork unitOfWork,
    IVehicleRepository vehicles,
    IStateChangeOperationRepository stateChanges,
    IVehicleBlockVerifier blocks,
    IVehicleAuthorizationService authorization,
    TimeProvider clock
) : IVehicleEditGuard
{
    public async Task EnsureNoStateChangeInProgressAsync(Vehicle vehicle, CancellationToken ct)
    {
        if (await stateChanges.HasUnfinishedAsync(vehicle.SchoolId, vehicle.VehicleId, ct))
        {
            throw new ConflictException(ErrorMessages.StateChangeInProgress);
        }
    }

    public async Task<Vehicle> RequireEditableAsync(
        Guid schoolId,
        Guid vehicleId,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        Vehicle vehicle;
        StateChangeOperation? deactivation;
        await using (var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct))
        {
            vehicle = await vehicles.FindAsync(schoolId, vehicleId, ct) ?? throw new NotFoundException();
            await EnsureNoStateChangeInProgressAsync(vehicle, ct);
            if (vehicle.Status != VehicleStatus.Inactive)
            {
                throw new ConflictException(ErrorMessages.VehicleMustBeInactive);
            }

            deactivation = await blocks.FindBlockingDeactivationAsync(schoolId, vehicleId, ct);
        }

        if (deactivation is not null)
        {
            await blocks.RequireActiveBlockAsync(
                schoolId,
                vehicleId,
                deactivation.OperationId,
                deactivation.BlockId,
                ct
            );
        }

        authorization.RequireValidSession(actor, clock.GetUtcNow());
        return vehicle;
    }

    public async Task EnsureUnchangedSinceVerifiedAsync(
        Vehicle vehicle,
        Vehicle verified,
        long expectedRevision,
        CancellationToken ct
    )
    {
        await EnsureNoStateChangeInProgressAsync(vehicle, ct);
        VehicleCommandValidator.RequireCurrentRevision(verified.Revision, vehicle.Revision);
        VehicleCommandValidator.RequireCurrentRevision(expectedRevision, vehicle.Revision);
    }
}
