namespace Vairas.VehicleManagement.Business.Dtos;

/// <summary>
/// A vehicle with its categories and teacher assignments. It is saved as JSON inside the result of a command, so
/// the names and the order of the properties must not change.
/// </summary>
public sealed record VehicleDto(
    Guid VehicleId,
    Guid SchoolId,
    Guid BranchId,
    string RegistrationCountryCode,
    string RegistrationNumber,
    string Manufacturer,
    string Model,
    short ManufactureYear,
    Transmission Transmission,
    VehicleStatus Status,
    long Revision,
    string[] Categories,
    TeacherAssignmentDto[] TeacherAssignments
);
