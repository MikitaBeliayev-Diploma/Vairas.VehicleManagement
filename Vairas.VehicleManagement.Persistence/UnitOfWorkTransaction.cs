namespace Vairas.VehicleManagement.Persistence;

internal sealed class UnitOfWorkTransaction(VehicleDbContext db, IDbContextTransaction transaction)
    : IUnitOfWorkTransaction
{
    public Task CommitAsync(CancellationToken ct)
    {
        return transaction.CommitAsync(ct);
    }

    /// <summary>
    /// One operation runs several short transactions in a row on the same context. Forgetting the tracked entities
    /// here makes the next transaction read the current rows, and keeps changes of a rolled-back transaction from
    /// being saved by a later one.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await transaction.DisposeAsync();
        db.ChangeTracker.Clear();
    }
}
