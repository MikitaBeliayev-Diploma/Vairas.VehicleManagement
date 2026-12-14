namespace Vairas.VehicleManagement.Business.Commands;

/// <summary>Replaces the supported categories of an inactive vehicle at the expected revision.</summary>
public sealed record ReplaceCategoriesCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid VehicleId { get; init; }
    public required string IdempotencyKey { get; init; }
    public required long ExpectedRevision { get; init; }
    public required string[] Categories { get; init; }
}
