namespace Vairas.VehicleManagement.Controllers.VehicleOperations;

[Authorize(Policy = "VehicleEntry"), Route("api/v1/vehicles/{vehicleId:guid}/state-change-operations")]
public sealed class VehicleOperationsController(IVehicleStateChangeService service, IVehicleActorFactory actors)
    : BaseApiController
{
    /// <summary>Persist a planned deactivation or activation Saga; accepted does not mean completed.</summary>
    [
        HttpPost(Name = "requestVehicleStateChange"),
        ProducesResponseType<StateChangeResponse>(202),
        ProducesResponseType<StateChangeResponse>(200)
    ]
    public async Task<ActionResult<StateChangeResponse>> RequestChange(
        Guid vehicleId,
        [FromQuery] Guid schoolId,
        StateChangeRequest request,
        [FromHeader(Name = "Idempotency-Key")] string key,
        CancellationToken ct
    )
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToCommand(schoolId, vehicleId, key, CorrelationMiddleware.Id(HttpContext));
        var operation = await service.RequestStateChangeAsync(command, actor, ct);
        var response = operation.ToResponse();
        if (operation.IsFinished)
        {
            return Ok(response);
        }

        Response.Headers.RetryAfter = "2";
        return Accepted(
            $"/api/v1/vehicles/{vehicleId:D}/state-change-operations/{operation.OperationId:D}?schoolId={schoolId:D}",
            response
        );
    }

    /// <summary>Read the authoritative persisted state after acceptance or an uncertain client timeout.</summary>
    [HttpGet("{operationId:guid}", Name = "getVehicleStateChangeOperation")]
    public async Task<ActionResult<StateChangeResponse>> Get(
        Guid vehicleId,
        Guid operationId,
        [FromQuery] Guid schoolId,
        CancellationToken ct
    )
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var operation = await service.GetStateChangeAsync(schoolId, vehicleId, operationId, actor, ct);
        return Ok(operation.ToResponse());
    }
}
