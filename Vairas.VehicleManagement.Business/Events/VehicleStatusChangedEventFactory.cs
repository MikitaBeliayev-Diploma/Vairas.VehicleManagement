namespace Vairas.VehicleManagement.Business.Events;

public static class VehicleStatusChangedEventFactory
{
    /// <summary>The outbox message that tells other services the vehicle became active or inactive.</summary>
    public static OutboxMessage Create(StateChangeOperation operation, Vehicle vehicle, DateTimeOffset effectiveAt)
    {
        var activated = vehicle.Status == VehicleStatus.Active;
        return new()
        {
            MessageId = Guid.NewGuid(),
            SchoolId = operation.SchoolId,
            VehicleId = operation.VehicleId,
            EventType = activated ? VehicleEventTypes.VehicleActivated : VehicleEventTypes.VehicleDeactivated,
            AggregateVersion = vehicle.Revision,
            PayloadJson = activated
                ? JsonSerializer.Serialize(
                    new VehicleActivatedPayload(operation.SchoolId, vehicle.BranchId, operation.VehicleId, effectiveAt),
                    StoredJson.Options
                )
                : JsonSerializer.Serialize(
                    new VehicleDeactivatedPayload(
                        operation.SchoolId,
                        vehicle.BranchId,
                        operation.VehicleId,
                        effectiveAt,
                        operation.Reason
                    ),
                    StoredJson.Options
                ),
            CorrelationId = operation.CorrelationId,
            OccurredAt = effectiveAt,
            NextAttemptAt = effectiveAt,
        };
    }
}
