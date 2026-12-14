namespace Vairas.VehicleManagement.Business.Dtos;

/// <summary>Confirms that a vehicle belongs to a school; valid for a short time only.</summary>
public sealed record VehicleOwnershipSnapshotDto(
    Guid VehicleId,
    Guid SchoolId,
    long Revision,
    bool GateSupported,
    DateTimeOffset ValidUntil
);
