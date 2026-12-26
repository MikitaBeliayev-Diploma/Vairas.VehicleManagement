namespace Vairas.VehicleManagement.Business.Dtos;

public sealed record StateChangeOperationDto(
    Guid OperationId,
    Guid VehicleId,
    StateChangeType OperationType,
    SagaStatus Status,
    Guid? BlockId,
    VehicleStatus? ResultVehicleStatus,
    string? ErrorCode,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
)
{
    /// <summary>A finished operation will not change any more.</summary>
    public bool IsFinished => Status is SagaStatus.Completed or SagaStatus.Rejected;
}
