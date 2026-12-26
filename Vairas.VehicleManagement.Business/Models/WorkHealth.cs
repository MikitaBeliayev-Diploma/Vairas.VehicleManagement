namespace Vairas.VehicleManagement.Business.Models;

public sealed record WorkHealth(
    long PendingSagas,
    long RecoverySagas,
    double OldestSagaSeconds,
    long PendingOutbox,
    double OldestOutboxSeconds
);
