namespace Vairas.VehicleManagement.Configuration;

public static class HealthChecksConfiguration
{
    private const string DatabaseCheckName = "database";
    private const string ReadyTag = "ready";

    public static IServiceCollection AddServiceHealthChecks(this IServiceCollection services)
    {
        services
            .AddHealthChecks()
            .AddDbContextCheck<VehicleDbContext>(
                DatabaseCheckName,
                tags: [ReadyTag],
                customTestQuery: CanReadEveryTableAsync
            );
        return services;
    }

    /// <summary>
    /// Ready means the migrations are applied and the service may read its tables and its work queue, not only
    /// that a connection opens. The results are not used: a missing table, a missing function or a lost grant
    /// makes a query throw. No school is selected here, so row-level security shows these queries no rows.
    /// </summary>
    private static async Task<bool> CanReadEveryTableAsync(VehicleDbContext db, CancellationToken ct)
    {
        await db.Vehicles.AnyAsync(ct);
        await db.VehicleCategories.AnyAsync(ct);
        await db.TeacherAssignments.AnyAsync(ct);
        await db.Maintenances.AnyAsync(ct);
        await db.VehicleOperations.AnyAsync(ct);
        await db.CommandRequests.AnyAsync(ct);
        await db.StateChangeOperations.AnyAsync(ct);
        await db.OutboxMessages.AnyAsync(ct);
        // The worker finds its work through two database functions; the repository already knows how to call them.
        var workQueue = new WorkQueueRepository(db);
        await workQueue.ListDueStateChangesAsync(take: 1, ct);
        await workQueue.GetHealthAsync(ct);
        return true;
    }

    public static WebApplication MapServiceHealthChecks(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks(
            "/health/ready",
            new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) }
        );
        return app;
    }
}
