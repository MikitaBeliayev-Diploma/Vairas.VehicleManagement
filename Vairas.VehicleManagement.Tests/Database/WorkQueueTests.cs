namespace Vairas.VehicleManagement.Tests.Database;

/// <summary>
/// The work queue kept in the database: leases of state changes and delivery of outbox messages. The rows are
/// made by real requests; the processor and the dispatcher are called as the background worker calls them.
/// </summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class WorkQueueTests : IntegrationTestBase
{
    [SetUp]
    public void ConnectScheduling()
    {
        Env.SchedulingEnabled = true;
    }

    [Test]
    public async Task Expired_or_taken_worker_lease_is_not_executed()
    {
        var id = await CreateVehicleAsync();
        var operation = await ChangeAsync(id, StateChangeType.Reactivate);
        await TestDatabase.ExecuteAsync(
            Env.Database.OwnerConnection,
            $"UPDATE vehicle_state_change_operation SET lease_token=gen_random_uuid(),lease_until=clock_timestamp()+interval '1 minute' WHERE operation_id='{operation}'"
        );
        Assert.That(await ProcessAsync(operation, makeDue: false), Is.False);
        Assert.That(await ProcessAsync(Guid.NewGuid(), makeDue: false), Is.False);

        await TestDatabase.ExecuteAsync(
            Env.Database.OwnerConnection,
            $"UPDATE vehicle_state_change_operation SET lease_until=clock_timestamp()-interval '1 second' WHERE operation_id='{operation}'"
        );
        await FinishAsync(operation);

        Assert.That((await OperationAsync(operation)).Status, Is.EqualTo(SagaStatus.Completed));
    }

    [Test]
    public async Task Outbox_retries_stable_message_identity_and_never_republishes_a_delivered_row()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        Guid message;
        await using (var db = Env.Database.OwnerDb())
        {
            message = (await db.Set<OutboxMessage>().SingleAsync(x => x.VehicleId == id)).MessageId;
        }

        Env.PublisherFails();
        await DispatchAsync(message);
        Assert.That((await OutboxAsync(message)).PublishedAt, Is.Null);
        Assert.That(await DispatchAsync(message), Is.False);

        await TestDatabase.ExecuteAsync(
            Env.Database.OwnerConnection,
            $"UPDATE outbox_message SET next_attempt_at=clock_timestamp()-interval '1 second' WHERE message_id='{message}'"
        );
        Env.PublisherDelivers();
        await DispatchAsync(message);

        Assert.That(Env.PublishedMessageIds, Is.EqualTo(new[] { message }));
        Assert.That((await OutboxAsync(message)).PublishedAt, Is.Not.Null);
        Assert.That(await DispatchAsync(message), Is.False);
        Assert.That(await DispatchAsync(Guid.NewGuid()), Is.False);
        Assert.That(
            await TestDatabase.ScalarAsync(
                Env.Database.OwnerConnection,
                $"SELECT count(*) FROM vm_due_work(true,100) WHERE item_id='{message}'"
            ),
            Is.EqualTo("0")
        );
    }
}
