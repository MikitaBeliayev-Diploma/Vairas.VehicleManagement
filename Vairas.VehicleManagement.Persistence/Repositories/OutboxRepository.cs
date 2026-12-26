namespace Vairas.VehicleManagement.Persistence.Repositories;

public sealed class OutboxRepository(VehicleDbContext db) : IOutboxRepository
{
    public Task<OutboxMessage?> FindAsync(Guid schoolId, Guid messageId, CancellationToken ct)
    {
        return db.OutboxMessages.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.MessageId == messageId, ct);
    }

    public void Add(OutboxMessage message)
    {
        db.OutboxMessages.Add(message);
    }
}
