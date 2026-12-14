namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IVehicleService
{
    Task<VehicleListDto> ListVehiclesAsync(
        Guid schoolId,
        Guid? after,
        int limit,
        VehicleActor actor,
        CancellationToken ct
    );
    Task<VehicleDto> GetVehicleAsync(Guid schoolId, Guid vehicleId, VehicleActor actor, CancellationToken ct);
    Task<VehicleMutationDto> CreateVehicleAsync(CreateVehicleCommand command, VehicleActor actor, CancellationToken ct);
    Task<VehicleMutationDto> UpdateVehicleAsync(UpdateVehicleCommand command, VehicleActor actor, CancellationToken ct);
    Task<VehicleMutationDto> ReplaceCategoriesAsync(
        ReplaceCategoriesCommand command,
        VehicleActor actor,
        CancellationToken ct
    );
    Task<VehicleMutationDto> ReplaceTeacherAssignmentsAsync(
        ReplaceTeacherAssignmentsCommand command,
        VehicleActor actor,
        CancellationToken ct
    );
}
