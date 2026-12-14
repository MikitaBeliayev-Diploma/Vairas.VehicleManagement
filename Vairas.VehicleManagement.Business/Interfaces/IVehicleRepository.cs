namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>Vehicles with their supported categories and teacher assignments.</summary>
public interface IVehicleRepository
{
    Task<Vehicle?> FindAsync(Guid schoolId, Guid vehicleId, CancellationToken ct);
    Task<Vehicle?> FindByRegistrationAsync(Guid schoolId, string countryCode, string number, CancellationToken ct);

    /// <summary>Vehicles of the school ordered by identifier, starting after the cursor.</summary>
    Task<IReadOnlyList<Vehicle>> ListPageAsync(Guid schoolId, Guid? after, int take, CancellationToken ct);
    void Add(Vehicle vehicle);

    Task<IReadOnlyList<VehicleCategory>> ListCategoriesAsync(Guid schoolId, Guid vehicleId, CancellationToken ct);
    Task<bool> HasCategoryAsync(Guid schoolId, Guid vehicleId, string categoryCode, CancellationToken ct);
    void AddCategory(VehicleCategory category);
    void RemoveCategory(VehicleCategory category);

    Task<IReadOnlyList<TeacherAssignment>> ListTeacherAssignmentsAsync(
        Guid schoolId,
        Guid vehicleId,
        CancellationToken ct
    );
    Task<TeacherAssignment?> FindTeacherAssignmentAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid teacherId,
        CancellationToken ct
    );
    void AddTeacherAssignment(TeacherAssignment assignment);
    void RemoveTeacherAssignment(TeacherAssignment assignment);
}
