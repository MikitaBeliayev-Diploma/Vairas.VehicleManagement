namespace Vairas.VehicleManagement.Business.Services;

public sealed class VehicleCommandJournal(
    ICommandRequestRepository commandRequests,
    IVehicleOperationRepository operations
) : IVehicleCommandJournal
{
    public async Task<VehicleMutationDto?> FindSavedResultAsync(VehicleCommandContext command, CancellationToken ct)
    {
        var prior = await commandRequests.FindAsync(
            command.SchoolId,
            command.Actor.UserId,
            command.CommandName,
            command.IdempotencyKey,
            ct
        );
        CommandFingerprint.RequireSameCommand(prior, command.Fingerprint);
        return prior?.ToReplayedDto();
    }

    public void Record(
        VehicleCommandContext command,
        VehicleMutationDto result,
        long? expectedRevision,
        DateTimeOffset now
    )
    {
        operations.Add(
            new VehicleOperation
            {
                OperationId = result.OperationId,
                SchoolId = command.SchoolId,
                VehicleId = result.Resource.VehicleId,
                ActorUserId = command.Actor.UserId,
                Channel = Channel.Web,
                CommandName = command.CommandName,
                RequestFingerprint = command.Fingerprint,
                ExpectedVehicleRevision = expectedRevision,
                ResultingVehicleRevision = result.Resource.Revision,
                RecordedAt = now,
            }
        );
        commandRequests.Add(
            new CommandRequest
            {
                RequestId = result.OperationId,
                SchoolId = command.SchoolId,
                ActorUserId = command.Actor.UserId,
                IdempotencyKey = command.IdempotencyKey,
                CommandName = command.CommandName,
                Fingerprint = command.Fingerprint,
                VehicleId = result.Resource.VehicleId,
                ResponseJson = JsonSerializer.Serialize(result, StoredJson.Options),
                CreatedAt = now,
            }
        );
    }
}
