namespace Vairas.VehicleManagement.Mappings;

public static class StateChangeOperationMappings
{
    public static RequestStateChangeCommand ToCommand(
        this StateChangeRequest request,
        Guid schoolId,
        Guid vehicleId,
        string key,
        string correlationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            VehicleId = vehicleId,
            IdempotencyKey = key,
            OperationType = request.OperationType,
            ExpectedVehicleRevision = request.ExpectedVehicleRevision,
            Reason = request.Reason,
            CorrelationId = correlationId,
        };
    }

    public static StateChangeResponse ToResponse(this StateChangeOperationDto operation)
    {
        return new(
            operation.OperationId,
            operation.VehicleId,
            operation.OperationType,
            operation.Status,
            operation.BlockId,
            operation.ResultVehicleStatus,
            operation.ErrorCode,
            operation.CreatedAt,
            operation.UpdatedAt
        );
    }
}
