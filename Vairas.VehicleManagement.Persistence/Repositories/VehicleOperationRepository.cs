namespace Vairas.VehicleManagement.Persistence.Repositories;

public sealed class VehicleOperationRepository(VehicleDbContext db) : IVehicleOperationRepository
{
    public Task<bool> HasCreationRecordAsync(Guid schoolId, Guid vehicleId, CancellationToken ct)
    {
        return db.VehicleOperations.AnyAsync(
            x => x.SchoolId == schoolId && x.VehicleId == vehicleId && x.CommandName == CommandNames.CreateVehicle,
            ct
        );
    }

    public void Add(VehicleOperation operation)
    {
        db.VehicleOperations.Add(operation);
    }
}
