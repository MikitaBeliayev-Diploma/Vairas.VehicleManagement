namespace Vairas.VehicleManagement.Mappings;

public static class VehicleMappings
{
    public static CreateVehicleCommand ToCommand(this CreateVehicleRequest request, Guid schoolId, string key)
    {
        return new()
        {
            SchoolId = schoolId,
            IdempotencyKey = key,
            BranchId = request.BranchId,
            RegistrationCountryCode = request.RegistrationCountryCode,
            RegistrationNumber = request.RegistrationNumber,
            Manufacturer = request.Manufacturer,
            Model = request.Model,
            ManufactureYear = request.ManufactureYear,
            Transmission = request.Transmission,
            Categories = request.Categories,
        };
    }

    public static UpdateVehicleCommand ToCommand(
        this UpdateVehicleRequest request,
        Guid schoolId,
        Guid vehicleId,
        string key
    )
    {
        return new()
        {
            SchoolId = schoolId,
            VehicleId = vehicleId,
            IdempotencyKey = key,
            ExpectedRevision = request.ExpectedRevision,
            RegistrationCountryCode = request.RegistrationCountryCode,
            RegistrationNumber = request.RegistrationNumber,
            Manufacturer = request.Manufacturer,
            Model = request.Model,
            ManufactureYear = request.ManufactureYear,
            Transmission = request.Transmission,
        };
    }

    public static ReplaceCategoriesCommand ToCommand(
        this ReplaceCategoriesRequest request,
        Guid schoolId,
        Guid vehicleId,
        string key
    )
    {
        return new()
        {
            SchoolId = schoolId,
            VehicleId = vehicleId,
            IdempotencyKey = key,
            ExpectedRevision = request.ExpectedRevision,
            Categories = request.Categories,
        };
    }

    public static ReplaceTeacherAssignmentsCommand ToCommand(
        this ReplaceTeacherAssignmentsRequest request,
        Guid schoolId,
        Guid vehicleId,
        string key
    )
    {
        return new()
        {
            SchoolId = schoolId,
            VehicleId = vehicleId,
            IdempotencyKey = key,
            ExpectedRevision = request.ExpectedRevision,
            TeacherIds = request.TeacherIds,
        };
    }

    public static VehicleResponse ToResponse(this VehicleDto vehicle)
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
            vehicle.Categories,
            vehicle
                .TeacherAssignments.Select(x => new TeacherAssignmentResponse(
                    x.TeacherId,
                    x.SchoolMembershipId,
                    x.AssignedAt
                ))
                .ToArray()
        );
    }

    public static MutationResponse ToResponse(this VehicleMutationDto result)
    {
        return new(result.OperationId, result.Resource.ToResponse(), result.Replayed);
    }

    public static VehicleListResponse ToResponse(this VehicleListDto page)
    {
        return new(page.Items.Select(x => x.ToResponse()).ToArray(), page.NextCursor);
    }
}
