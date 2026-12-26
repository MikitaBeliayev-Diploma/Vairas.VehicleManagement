namespace Vairas.VehicleManagement.Domain.Entities;

public enum SagaStatus
{
    Pending,
    Blocking,
    SchedulingBlocked,
    ApplyingVehicleState,
    ReleasingBlock,
    Completed,
    Rejected,
    NeedsRecovery,
}
