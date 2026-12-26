namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>
/// Remembers what every command returned, so that a repeated command gets the same answer and changes nothing.
/// </summary>
public interface IVehicleCommandJournal
{
    /// <summary>
    /// The result the same command saved under the same key, or null when the command is new. A key that was used
    /// for a different command is refused with <see cref="ConflictException"/>.
    /// </summary>
    Task<VehicleMutationDto?> FindSavedResultAsync(VehicleCommandContext command, CancellationToken ct);

    /// <summary>Adds the journal entry and the idempotency record of a command that changed a vehicle.</summary>
    void Record(VehicleCommandContext command, VehicleMutationDto result, long? expectedRevision, DateTimeOffset now);
}
