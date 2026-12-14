namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IOutboxRepository
{
    Task<OutboxMessage?> FindAsync(Guid schoolId, Guid messageId, CancellationToken ct);
    void Add(OutboxMessage message);
}
