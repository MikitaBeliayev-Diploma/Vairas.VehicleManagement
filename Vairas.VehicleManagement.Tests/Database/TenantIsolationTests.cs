namespace Vairas.VehicleManagement.Tests.Database;

/// <summary>Rules the database enforces by itself: row-level security per school and an operation journal that cannot be rewritten.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class TenantIsolationTests : IntegrationTestBase
{
    [Test]
    public async Task Tenant_RLS_and_receipt_immutability_are_enforced_by_database()
    {
        var created = await CreateVehicleWithReceiptAsync();
        Assert.That(
            await TestDatabase.ScalarAsync(Env.Database.RuntimeConnection, "SELECT count(*) FROM vehicle"),
            Is.EqualTo("0")
        );
        await using (var connection = new NpgsqlConnection(Env.Database.RuntimeConnection))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using var configure = new NpgsqlCommand(
                "SELECT set_config('vairas.school_id',@school,true)",
                connection
            );
            configure.Parameters.AddWithValue("school", Guid.NewGuid().ToString("D"));
            await configure.ExecuteNonQueryAsync();
            await using var count = new NpgsqlCommand("SELECT count(*) FROM vehicle", connection);
            Assert.That(await count.ExecuteScalarAsync(), Is.EqualTo(0L));
        }
        var immutable = Assert.ThrowsAsync<PostgresException>(async () =>
            await TestDatabase.ExecuteAsync(
                Env.Database.OwnerConnection,
                $"UPDATE vehicle_operation SET reason='tampered' WHERE operation_id='{created.OperationId}'"
            )
        );
        Assert.That(immutable!.SqlState, Is.EqualTo("23514"));
        Assert.ThrowsAsync<PostgresException>(async () =>
            await TestDatabase.ExecuteAsync(
                Env.Database.OwnerConnection,
                $"UPDATE vehicle SET branch_id='{Guid.NewGuid()}',revision=revision+1 WHERE vehicle_id='{created.Resource.VehicleId}'"
            )
        );
        await using var scope = Env.Factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await using var foreign = await unitOfWork.BeginTransactionAsync(Guid.NewGuid(), write: false, default);
        // The query does not filter by school on purpose: only row-level security may hide the row.
        var vehicles = scope.ServiceProvider.GetRequiredService<VehicleDbContext>().Vehicles;
        Assert.That(await vehicles.SingleOrDefaultAsync(x => x.VehicleId == created.Resource.VehicleId), Is.Null);
    }
}
