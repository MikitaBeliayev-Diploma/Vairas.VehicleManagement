namespace Vairas.VehicleManagement.Business.Mappings;

public static class VehicleMappings
{
    public static VehicleDto ToDto(
        this Vehicle vehicle,
        IEnumerable<VehicleCategory> categories,
        IEnumerable<TeacherAssignment> teacherAssignments
    )
    {
        return new(
            vehicle.VehicleId,
            vehicle.SchoolId,
            vehicle.BranchId,
            vehicle.RegistrationCountryCode,
            vehicle.RegistrationNumber,
            vehicle.Manufacturer,
            vehicle.Model,
            vehicle.ManufactureYear,
            vehicle.Transmission,
            vehicle.Status,
            vehicle.Revision,
            categories.Select(x => x.CategoryCode).Order(StringComparer.Ordinal).ToArray(),
            teacherAssignments
                .OrderBy(x => x.TeacherId)
                .Select(x => new TeacherAssignmentDto(x.TeacherId, x.SchoolMembershipId, x.AssignedAt))
                .ToArray()
        );
    }
}
