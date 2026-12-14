namespace Vairas.VehicleManagement.Persistence;

public sealed class UnitOfWork(VehicleDbContext db) : IUnitOfWork
{
    /// <summary>All writers of one school take the same advisory lock; the number separates it from other locks.</summary>
    private const int SchoolLockSeed = 731;

    /// <summary>
    /// The three statements below have no equivalent in EF Core, so they stay raw SQL. All of them last until the
    /// transaction ends.
    /// </summary>
    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(Guid schoolId, bool write, CancellationToken ct)
    {
        var school = schoolId.ToString("D");
        var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Row-level security shows only the rows of this school; without the setting no row is visible.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('vairas.school_id',{school},true)", ct);
            // A statement waits for a row lock a few seconds at most instead of hanging.
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='5s'", ct);
            if (write)
            {
                // The lock serializes the commands of a school, including the creation of a vehicle and the claim
                // of an idempotency key, when there is no row to lock yet. The workers take it too.
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({school},{SchoolLockSeed}))",
                    ct
                );
            }

            return new UnitOfWorkTransaction(db, transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task SaveChangesAsync(CancellationToken ct)
    {
        return db.SaveChangesAsync(ct);
    }

    /// <summary>EF Core cannot ask the server for its clock, so this is a raw statement.</summary>
    public Task<DateTimeOffset> GetDatabaseTimeAsync(CancellationToken ct)
    {
        return db.Database.SqlQueryRaw<DateTimeOffset>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct);
    }
}
