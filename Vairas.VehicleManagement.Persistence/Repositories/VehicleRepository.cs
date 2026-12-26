namespace Vairas.VehicleManagement.Persistence.Repositories;

public sealed class VehicleRepository(VehicleDbContext db) : IVehicleRepository
{
    public Task<Vehicle?> FindAsync(Guid schoolId, Guid vehicleId, CancellationToken ct)
    {
        return db.Vehicles.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.VehicleId == vehicleId, ct);
    }

    public Task<Vehicle?> FindByRegistrationAsync(
        Guid schoolId,
        string countryCode,
        string number,
        CancellationToken ct
    )
    {
        return db.Vehicles.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.RegistrationCountryCode == countryCode && x.RegistrationNumber == number,
            ct
        );
    }

    public async Task<IReadOnlyList<Vehicle>> ListPageAsync(Guid schoolId, Guid? after, int take, CancellationToken ct)
    {
        var vehicles = db.Vehicles.AsNoTracking().Where(x => x.SchoolId == schoolId);
        if (after is { } cursor)
        {
            vehicles = vehicles.Where(x => x.VehicleId.CompareTo(cursor) > 0);
        }

        return await vehicles.OrderBy(x => x.VehicleId).Take(take).ToArrayAsync(ct);
    }

    public void Add(Vehicle vehicle)
    {
        db.Vehicles.Add(vehicle);
    }

    public async Task<IReadOnlyList<VehicleCategory>> ListCategoriesAsync(
        Guid schoolId,
        Guid vehicleId,
        CancellationToken ct
    )
    {
        return await db
            .VehicleCategories.Where(x => x.SchoolId == schoolId && x.VehicleId == vehicleId)
            .ToListAsync(ct);
    }

    public Task<bool> HasCategoryAsync(Guid schoolId, Guid vehicleId, string categoryCode, CancellationToken ct)
    {
        return db.VehicleCategories.AnyAsync(
            x => x.SchoolId == schoolId && x.VehicleId == vehicleId && x.CategoryCode == categoryCode,
            ct
        );
    }

    public void AddCategory(VehicleCategory category)
    {
        db.VehicleCategories.Add(category);
    }

    public void RemoveCategory(VehicleCategory category)
    {
        db.VehicleCategories.Remove(category);
    }

    public async Task<IReadOnlyList<TeacherAssignment>> ListTeacherAssignmentsAsync(
        Guid schoolId,
        Guid vehicleId,
        CancellationToken ct
    )
    {
        return await db
            .TeacherAssignments.Where(x => x.SchoolId == schoolId && x.VehicleId == vehicleId)
            .ToListAsync(ct);
    }

    public Task<TeacherAssignment?> FindTeacherAssignmentAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid teacherId,
        CancellationToken ct
    )
    {
        return db.TeacherAssignments.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.VehicleId == vehicleId && x.TeacherId == teacherId,
            ct
        );
    }

    public void AddTeacherAssignment(TeacherAssignment assignment)
    {
        db.TeacherAssignments.Add(assignment);
    }

    public void RemoveTeacherAssignment(TeacherAssignment assignment)
    {
        db.TeacherAssignments.Remove(assignment);
    }
}
