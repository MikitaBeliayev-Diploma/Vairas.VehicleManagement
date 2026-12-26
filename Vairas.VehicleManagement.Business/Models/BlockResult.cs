namespace Vairas.VehicleManagement.Business.Models;

/// <summary>What Scheduling stored for a block or release command.</summary>
public sealed record BlockResult(Guid OperationId, Guid VehicleId, string Status, Guid? BlockId, string? ErrorCode);
