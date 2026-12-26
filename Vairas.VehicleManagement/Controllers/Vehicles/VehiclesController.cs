namespace Vairas.VehicleManagement.Controllers.Vehicles;

[Authorize(Policy = AuthorizationPolicies.VehicleEntry), Route("api/v1/schools/{schoolId:guid}/vehicles")]
public sealed class VehiclesController(IVehicleService service, IVehicleActorFactory actors) : VairasApiBaseController
{
    /// <summary>List vehicles in the administrator's current school scope.</summary>
    [HttpGet(Name = "listVehicles")]
    public async Task<ActionResult<VehicleListResponse>> List(
        Guid schoolId,
        Guid? after,
        CancellationToken ct,
        int limit = 50
    )
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var page = await service.ListVehiclesAsync(schoolId, after, limit, actor, ct);
        return Ok(page.ToResponse());
    }

    /// <summary>Read one vehicle under current school administrator authority.</summary>
    [HttpGet("{vehicleId:guid}", Name = "getVehicle")]
    public async Task<ActionResult<VehicleResponse>> Get(Guid schoolId, Guid vehicleId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var vehicle = await service.GetVehicleAsync(schoolId, vehicleId, actor, ct);
        return Ok(vehicle.ToResponse());
    }

    /// <summary>Create an inactive vehicle and its nonempty supported category collection atomically.</summary>
    [
        HttpPost(Name = "createVehicle"),
        ProducesResponseType<MutationResponse>(201),
        ProducesResponseType<MutationResponse>(200)
    ]
    public async Task<ActionResult<MutationResponse>> Create(
        Guid schoolId,
        CreateVehicleRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var result = await service.CreateVehicleAsync(request.ToCommand(schoolId, key), actor, ct);
        var response = result.ToResponse();
        return result.Replayed
            ? Ok(response)
            : Created($"/api/v1/schools/{schoolId:D}/vehicles/{result.Resource.VehicleId:D}", response);
    }

    /// <summary>Replace the descriptive fields with an explicit expected revision.</summary>
    [HttpPatch("{vehicleId:guid}", Name = "updateVehicle")]
    public async Task<ActionResult<MutationResponse>> Update(
        Guid schoolId,
        Guid vehicleId,
        UpdateVehicleRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var result = await service.UpdateVehicleAsync(request.ToCommand(schoolId, vehicleId, key), actor, ct);
        return Ok(result.ToResponse());
    }

    /// <summary>Replace categories before first activation or after confirmed Scheduling blocking.</summary>
    [HttpPut("{vehicleId:guid}/categories", Name = "replaceVehicleCategories")]
    public async Task<ActionResult<MutationResponse>> Categories(
        Guid schoolId,
        Guid vehicleId,
        ReplaceCategoriesRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var result = await service.ReplaceCategoriesAsync(request.ToCommand(schoolId, vehicleId, key), actor, ct);
        return Ok(result.ToResponse());
    }

    /// <summary>Replace teacher assignments, binding each teacher to the exact current school membership.</summary>
    [HttpPut("{vehicleId:guid}/teacher-assignments", Name = "replaceVehicleTeacherAssignments")]
    public async Task<ActionResult<MutationResponse>> Teachers(
        Guid schoolId,
        Guid vehicleId,
        ReplaceTeacherAssignmentsRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var result = await service.ReplaceTeacherAssignmentsAsync(
            request.ToCommand(schoolId, vehicleId, key),
            actor,
            ct
        );
        return Ok(result.ToResponse());
    }
}
