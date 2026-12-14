namespace Vairas.VehicleManagement.Domain.Entities;

public sealed class CommandRequest
{
    public required Guid RequestId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid ActorUserId { get; init; }
    public string IdempotencyKey { get; init; } = "";
    public string CommandName { get; init; } = "";
    public string Fingerprint { get; init; } = "";
    public required Guid VehicleId { get; init; }
    public string? ResponseJson { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
