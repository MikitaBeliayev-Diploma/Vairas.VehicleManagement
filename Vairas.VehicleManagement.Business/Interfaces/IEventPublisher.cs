namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IEventPublisher
{
    Task PublishAsync(OutboxMessage message, CancellationToken ct);
}
