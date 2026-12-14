namespace Vairas.VehicleManagement.Persistence.Repositories;

public sealed class StateChangeOperationRepository(VehicleDbContext db) : IStateChangeOperationRepository
{
    public Task<StateChangeOperation?> FindAsync(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        return db.StateChangeOperations.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.OperationId == operationId,
            ct
        );
    }

    public Task<StateChangeOperation?> FindForVehicleAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid operationId,
        CancellationToken ct
    )
    {
        return db.StateChangeOperations.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.VehicleId == vehicleId && x.OperationId == operationId,
            ct
        );
    }

    public Task<bool> HasUnfinishedAsync(Guid schoolId, Guid vehicleId, CancellationToken ct)
    {
        return db.StateChangeOperations.AnyAsync(
            x =>
                x.SchoolId == schoolId
                && x.VehicleId == vehicleId
                && x.Status != SagaStatus.Completed
                && x.Status != SagaStatus.Rejected,
            ct
        );
    }

    public Task<StateChangeOperation?> FindLastCompletedAsync(Guid schoolId, Guid vehicleId, CancellationToken ct)
    {
        return db
            .StateChangeOperations.Where(x =>
                x.SchoolId == schoolId && x.VehicleId == vehicleId && x.Status == SagaStatus.Completed
            )
            .OrderByDescending(x => x.UpdatedAt)
            .ThenByDescending(x => x.OperationId)
            .FirstOrDefaultAsync(ct);
    }

    public void Add(StateChangeOperation operation)
    {
        db.StateChangeOperations.Add(operation);
    }
}
