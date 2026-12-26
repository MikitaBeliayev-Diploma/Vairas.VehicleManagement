namespace Vairas.VehicleManagement.Business.Models;

/// <summary>
/// What identifies one command of one actor. It is used to find a repetition of the command and to write the
/// journal entry and the idempotency record.
/// </summary>
public sealed record VehicleCommandContext(
    Guid SchoolId,
    VehicleActor Actor,
    string IdempotencyKey,
    string CommandName,
    string Fingerprint
);
