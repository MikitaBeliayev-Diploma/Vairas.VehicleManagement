namespace Vairas.VehicleManagement.Controllers.InternalVehicles.Responses;

/// <summary>Current operational preflight; never a reservation or a reusable admission permit.</summary>
public sealed record VehicleEligibilityResponse(
    Guid VehicleId,
    bool Eligible,
    VehicleStatus VehicleStatus,
    long VehicleVersion,
    string[] Reasons
);
