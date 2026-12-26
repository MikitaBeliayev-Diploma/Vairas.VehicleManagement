namespace Vairas.VehicleManagement.Business.Commands;

/// <summary>Replaces the teachers assigned to an inactive vehicle at the expected revision.</summary>
public sealed record ReplaceTeacherAssignmentsCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid VehicleId { get; init; }
    public required string IdempotencyKey { get; init; }
    public required long ExpectedRevision { get; init; }
    public required Guid[] TeacherIds { get; init; }
}
