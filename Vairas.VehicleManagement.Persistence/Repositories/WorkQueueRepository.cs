namespace Vairas.VehicleManagement.Persistence.Repositories;

/// <summary>
/// The worker looks for work across all schools, but row-level security shows a plain query only the rows of one
/// school. The two database functions used here run with the rights of their owner and return nothing but
/// identifiers and counters, so they are called with raw SQL.
/// </summary>
public sealed class WorkQueueRepository(VehicleDbContext db) : IWorkQueueRepository
{
    public Task<IReadOnlyList<WorkItem>> ListDueStateChangesAsync(int take, CancellationToken ct)
    {
        return ListDueAsync(outbox: false, take, ct);
    }

    public Task<IReadOnlyList<WorkItem>> ListDueOutboxMessagesAsync(int take, CancellationToken ct)
    {
        return ListDueAsync(outbox: true, take, ct);
    }

    public Task<WorkHealth> GetHealthAsync(CancellationToken ct)
    {
        return db.Database.SqlQueryRaw<WorkHealth>("SELECT * FROM public.vm_work_health()").SingleAsync(ct);
    }

    private async Task<IReadOnlyList<WorkItem>> ListDueAsync(bool outbox, int take, CancellationToken ct)
    {
        return await db
            .Database.SqlQuery<WorkItem>(
                $"SELECT school_id AS \"SchoolId\", item_id AS \"ItemId\" FROM public.vm_due_work({outbox},{take})"
            )
            .ToArrayAsync(ct);
    }
}
