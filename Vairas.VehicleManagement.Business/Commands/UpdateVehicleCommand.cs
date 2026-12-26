namespace Vairas.VehicleManagement.Business.Commands;

/// <summary>Replaces the descriptive fields of a vehicle at the expected revision.</summary>
public sealed record UpdateVehicleCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid VehicleId { get; init; }
    public required string IdempotencyKey { get; init; }
    public required long ExpectedRevision { get; init; }
    public required string RegistrationCountryCode { get; init; }
    public required string RegistrationNumber { get; init; }
    public required string Manufacturer { get; init; }
    public required string Model { get; init; }
    public required short ManufactureYear { get; init; }
    public required Transmission Transmission { get; init; }
}
