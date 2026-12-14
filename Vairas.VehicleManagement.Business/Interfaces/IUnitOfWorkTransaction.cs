namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>Rolls back on disposal unless it was committed. What was read inside it is not reused afterwards.</summary>
public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
}
