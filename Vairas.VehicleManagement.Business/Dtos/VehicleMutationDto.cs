namespace Vairas.VehicleManagement.Business.Dtos;

/// <summary>
/// The result of a command that changed a vehicle. It is saved as JSON with the idempotency record and returned
/// again when the command is repeated, so the names and the order of the properties must not change.
/// </summary>
public sealed record VehicleMutationDto(Guid OperationId, VehicleDto Resource, bool Replayed);
