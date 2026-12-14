namespace Vairas.VehicleManagement.Business.Mappings;

public static class StateChangeOperationMappings
{
    public static StateChangeOperationDto ToDto(this StateChangeOperation operation)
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
