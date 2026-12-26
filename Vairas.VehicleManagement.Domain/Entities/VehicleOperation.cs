namespace Vairas.VehicleManagement.Domain.Entities;

public sealed class VehicleOperation
{
    public required Guid OperationId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid VehicleId { get; init; }
    public Guid? MaintenanceId { get; init; }
    public Guid? ActorUserId { get; init; }
    public string? ActorService { get; init; }
    public Channel Channel { get; init; }
    public string CommandName { get; init; } = "";
    public string RequestFingerprint { get; init; } = "";
    public long? ExpectedVehicleRevision { get; init; }
    public long? ExpectedMaintenanceRevision { get; init; }
    public long ResultingVehicleRevision { get; init; }
    public long? ResultingMaintenanceRevision { get; init; }
    public string? Reason { get; init; }
    public Guid? ConfirmationId { get; init; }
    public DateTimeOffset? ConfirmedAt { get; init; }
    public DateTimeOffset RecordedAt { get; init; }
}
