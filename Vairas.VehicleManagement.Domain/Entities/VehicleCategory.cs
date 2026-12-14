namespace Vairas.VehicleManagement.Domain.Entities;

public sealed class VehicleCategory
{
    public required Guid VehicleId { get; init; }
    public required Guid SchoolId { get; init; }
    public string CategoryCode { get; init; } = "";
}
