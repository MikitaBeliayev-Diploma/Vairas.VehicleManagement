namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>Answers other services whether a vehicle can be used for a lesson right now.</summary>
public interface IVehicleEligibilityService
{
    Task<VehicleEligibilityDto> GetEligibilityAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid branchId,
        Guid teacherId,
        string category,
        CancellationToken ct
    );
    Task<SchedulingVehicleSnapshotDto> GetSchedulingSnapshotAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid branchId,
        Guid teacherId,
        string category,
        CancellationToken ct
    );
    Task<VehicleOwnershipSnapshotDto> GetOwnershipSnapshotAsync(Guid schoolId, Guid vehicleId, CancellationToken ct);
}
