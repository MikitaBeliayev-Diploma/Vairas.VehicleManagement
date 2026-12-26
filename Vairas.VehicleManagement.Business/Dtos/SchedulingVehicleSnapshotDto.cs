namespace Vairas.VehicleManagement.Business.Dtos;

/// <summary>What Scheduling needs to know about a vehicle for one lesson; valid for a short time only.</summary>
public sealed record SchedulingVehicleSnapshotDto(
    Guid VehicleId,
    Guid SchoolId,
    Guid TeacherId,
    Guid BranchId,
    string Category,
    long Revision,
    bool Eligible,
    bool GateSupported,
    DateTimeOffset ValidUntil
);
