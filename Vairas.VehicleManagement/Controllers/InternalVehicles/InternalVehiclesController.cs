namespace Vairas.VehicleManagement.Controllers.InternalVehicles;

[Route("internal/v1/vehicles")]
public sealed class InternalVehiclesController(IVehicleEligibilityService service) : VairasApiBaseController
{
    /// <summary>Return an exact resource snapshot and explicit durable gate capability to Scheduling.</summary>
    [
        HttpGet("{vehicleId:guid}/scheduling-eligibility", Name = "getSchedulingVehicleEligibility"),
        Authorize(Policy = AuthorizationPolicies.EligibilityRead)
    ]
    public async Task<ActionResult<SchedulingVehicleSnapshotResponse>> Scheduling(
        Guid vehicleId,
        Guid schoolId,
        Guid branchId,
        Guid teacherId,
        string category,
        CancellationToken ct
    )
    {
        var snapshot = await service.GetSchedulingSnapshotAsync(schoolId, vehicleId, branchId, teacherId, category, ct);
        return Ok(snapshot.ToResponse());
    }

    /// <summary>Verify tenant ownership before acquiring a durable Scheduling block.</summary>
    [
        HttpGet("{vehicleId:guid}/ownership", Name = "getSchedulingVehicleOwnership"),
        Authorize(Policy = AuthorizationPolicies.EligibilityRead)
    ]
    public async Task<ActionResult<VehicleOwnershipSnapshotResponse>> Ownership(
        Guid vehicleId,
        Guid schoolId,
        CancellationToken ct
    )
    {
        var snapshot = await service.GetOwnershipSnapshotAsync(schoolId, vehicleId, ct);
        return Ok(snapshot.ToResponse());
    }

    /// <summary>Check current status, category, exact teacher authority and branch; this is not a booking.</summary>
    [
        HttpGet("{vehicleId:guid}/eligibility", Name = "getVehicleEligibility"),
        Authorize(Policy = AuthorizationPolicies.EligibilityRead)
    ]
    public async Task<ActionResult<VehicleEligibilityResponse>> Eligibility(
        Guid vehicleId,
        Guid schoolId,
        Guid branchId,
        Guid teacherId,
        string category,
        CancellationToken ct
    )
    {
        var eligibility = await service.GetEligibilityAsync(schoolId, vehicleId, branchId, teacherId, category, ct);
        return Ok(eligibility.ToResponse());
    }
}
