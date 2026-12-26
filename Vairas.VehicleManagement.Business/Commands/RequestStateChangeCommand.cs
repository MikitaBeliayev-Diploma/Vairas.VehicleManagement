namespace Vairas.VehicleManagement.Business.Commands;

/// <summary>Asks to deactivate or reactivate a vehicle; the change itself is carried out step by step afterwards.</summary>
public sealed record RequestStateChangeCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid VehicleId { get; init; }
    public required string IdempotencyKey { get; init; }
    public required StateChangeType OperationType { get; init; }
    public required long ExpectedVehicleRevision { get; init; }
    public required string Reason { get; init; }
    public required string CorrelationId { get; init; }
}
