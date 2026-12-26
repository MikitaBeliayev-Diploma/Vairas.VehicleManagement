namespace Vairas.VehicleManagement.Business.Dtos;

public sealed record VehicleEligibilityDto(
    Guid VehicleId,
    bool Eligible,
    VehicleStatus VehicleStatus,
    long VehicleVersion,
    string[] Reasons
);
