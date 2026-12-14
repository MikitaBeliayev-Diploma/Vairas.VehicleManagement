namespace Vairas.VehicleManagement.Domain.Entities;

// Reserved canonical aggregate. No Maintenance write surface is enabled in v1.
public sealed class Maintenance
{
    public required Guid MaintenanceId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid VehicleId { get; init; }
    public MaintenanceType Type { get; set; }
    public DateTimeOffset ScheduledAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public MaintenanceStatus Status { get; set; }
    public string? Comment { get; set; }
    public long Revision { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}
