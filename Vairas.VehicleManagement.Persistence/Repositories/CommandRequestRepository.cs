namespace Vairas.VehicleManagement.Persistence.Repositories;

public sealed class CommandRequestRepository(VehicleDbContext db) : ICommandRequestRepository
{
    public Task<CommandRequest?> FindAsync(
        Guid schoolId,
        Guid actorUserId,
        string commandName,
        string idempotencyKey,
        CancellationToken ct
    )
    {
        return db.CommandRequests.SingleOrDefaultAsync(
            x =>
                x.SchoolId == schoolId
                && x.ActorUserId == actorUserId
                && x.CommandName == commandName
                && x.IdempotencyKey == idempotencyKey,
            ct
        );
    }

    public void Add(CommandRequest request)
    {
        db.CommandRequests.Add(request);
    }
}
