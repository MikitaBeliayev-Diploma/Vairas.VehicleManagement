namespace Vairas.VehicleManagement.Business.Commands;

/// <summary>Creates an inactive vehicle together with its supported categories.</summary>
public sealed record CreateVehicleCommand
{
    public required Guid SchoolId { get; init; }
    public required string IdempotencyKey { get; init; }
    public required Guid BranchId { get; init; }
    public required string RegistrationCountryCode { get; init; }
    public required string RegistrationNumber { get; init; }
    public required string Manufacturer { get; init; }
    public required string Model { get; init; }
    public required short ManufactureYear { get; init; }
    public required Transmission Transmission { get; init; }
    public required string[] Categories { get; init; }
}
