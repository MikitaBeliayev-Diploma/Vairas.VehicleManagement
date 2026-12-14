namespace Vairas.VehicleManagement.Controllers.InternalVehicles.Responses;

/// <summary>Minimal verified ownership for the Scheduling vehicle gate.</summary>
public sealed record VehicleOwnershipSnapshotResponse(
    Guid VehicleId,
    Guid SchoolId,
    long Revision,
    bool GateSupported,
    DateTimeOffset ValidUntil
);
