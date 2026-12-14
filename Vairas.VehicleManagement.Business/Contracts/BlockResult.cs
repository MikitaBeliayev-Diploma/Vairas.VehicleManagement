namespace Vairas.VehicleManagement.Business.Contracts;

public sealed record BlockResult(Guid OperationId, Guid VehicleId, string Status, Guid? BlockId, string? ErrorCode);
