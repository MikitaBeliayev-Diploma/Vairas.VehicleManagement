namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>One database transaction across the repositories, always inside one school.</summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Opens a transaction that sees only the rows of the school. A writing transaction also waits for the other
    /// writers of the same school, so two commands of one school never run at the same time.
    /// </summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(Guid schoolId, bool write, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>The clock of the database: the one clock all instances share for leases, retries and timestamps.</summary>
    Task<DateTimeOffset> GetDatabaseTimeAsync(CancellationToken ct);
}
