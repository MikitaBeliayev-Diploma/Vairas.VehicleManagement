namespace Vairas.VehicleManagement.Controllers.Vehicles.Requests;

/// <summary>Create an inactive vehicle with an explicit nonempty category set.</summary>
public sealed record CreateVehicleRequest(
    Guid BranchId,
    string RegistrationCountryCode,
    string RegistrationNumber,
    string Manufacturer,
    string Model,
    short ManufactureYear,
    Transmission Transmission,
    string[] Categories
);
