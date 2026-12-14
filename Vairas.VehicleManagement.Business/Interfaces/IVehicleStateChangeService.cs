namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IVehicleStateChangeService
{
    /// <summary>Stores the request; the change itself is carried out afterwards by <see cref="IStateChangeProcessor"/>.</summary>
    Task<StateChangeOperationDto> RequestStateChangeAsync(
        RequestStateChangeCommand command,
        VehicleActor actor,
        CancellationToken ct
    );
    Task<StateChangeOperationDto> GetStateChangeAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid operationId,
        VehicleActor actor,
        CancellationToken ct
    );
}
