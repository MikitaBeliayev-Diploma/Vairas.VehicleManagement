namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>Idempotency records: which command an actor already sent under a key and what it returned.</summary>
public interface ICommandRequestRepository
{
    Task<CommandRequest?> FindAsync(
        Guid schoolId,
        Guid actorUserId,
        string commandName,
        string idempotencyKey,
        CancellationToken ct
    );
    void Add(CommandRequest request);
}
