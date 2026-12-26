namespace Vairas.VehicleManagement.Tests.Api;

/// <summary>
/// Whole chains of the vehicle state change: the API accepts the request, the processor runs the steps one by one,
/// and every step is stored in PostgreSQL. Scheduling, School Management and User Management answer from
/// <see cref="DependencyServer"/>.
/// </summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class StateChangeApiTests : IntegrationTestBase
{
    private int releasesBefore;

    [SetUp]
    public void ConnectScheduling()
    {
        Env.SchedulingEnabled = true;
        releasesBefore = Env.Dependencies.Releases;
    }

    [Test]
    public async Task Disabled_Scheduling_returns_503_before_effects()
    {
        Env.SchedulingEnabled = false;
        var created = await CreateVehicleWithReceiptAsync();
        using var result = await Send(
            HttpMethod.Post,
            $"/api/v1/vehicles/{created.Resource.VehicleId}/state-change-operations?schoolId={Env.School}",
            new StateChangeRequest(StateChangeType.Reactivate, 1, "Planned activation"),
            Guid.NewGuid().ToString("D")
        );
        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        Assert.That(
            await TestDatabase.ScalarAsync(
                Env.Database.OwnerConnection,
                $"SELECT count(*) FROM vehicle_state_change_operation WHERE vehicle_id='{created.Resource.VehicleId}'"
            ),
            Is.EqualTo("0")
        );
        Assert.That((await result.Content.ReadAsStringAsync()), Does.Contain(ErrorMessages.SchedulingNotConnected));
    }

    [Test]
    public async Task PostgreSQL_Saga_is_restartable_and_outbox_matches_AsyncAPI_payload()
    {
        // The vehicle is created while Scheduling is not connected yet.
        Env.SchedulingEnabled = false;
        var created = await CreateVehicleWithReceiptAsync();
        Env.SchedulingEnabled = true;
        using var accepted = await Send(
            HttpMethod.Post,
            $"/api/v1/vehicles/{created.Resource.VehicleId}/state-change-operations?schoolId={Env.School}",
            new StateChangeRequest(StateChangeType.Reactivate, 1, "Planned activation"),
            Guid.NewGuid().ToString("D")
        );
        Assert.That(
            accepted.StatusCode,
            Is.EqualTo(HttpStatusCode.Accepted),
            await accepted.Content.ReadAsStringAsync()
        );
        var operation = (await accepted.Content.ReadFromJsonAsync<StateChangeResponse>(StoredJson.Options))!;
        Assert.That(accepted.Headers.Location!.IsAbsoluteUri, Is.False);
        await using (var scope = Env.Factory.Services.CreateAsyncScope())
        {
            var queue = scope.ServiceProvider.GetRequiredService<IWorkQueueRepository>();
            Assert.That(
                await queue.ListDueStateChangesAsync(25, default),
                Does.Contain(new WorkItem(Env.School, operation.OperationId))
            );
            Assert.That((await queue.GetHealthAsync(default)).PendingSagas, Is.GreaterThanOrEqualTo(1));
        }
        for (var i = 0; i < 2; i++)
        {
            await using var scope = Env.Factory.Services.CreateAsyncScope();
            Assert.That(
                await scope
                    .ServiceProvider.GetRequiredService<IStateChangeProcessor>()
                    .ProcessAsync(new(Env.School, operation.OperationId), default),
                Is.True
            );
        }
        using var status = await Env.Client.GetAsync(accepted.Headers.Location);
        Assert.That(
            (await status.Content.ReadFromJsonAsync<StateChangeResponse>(StoredJson.Options))!.Status,
            Is.EqualTo(SagaStatus.Completed)
        );
        await using var db = Env.Database.OwnerDb();
        var message = await db.Set<OutboxMessage>().SingleAsync(x => x.VehicleId == created.Resource.VehicleId);
        using var payload = JsonDocument.Parse(message.PayloadJson);
        Assert.That(
            payload.RootElement.EnumerateObject().Select(x => x.Name),
            Is.EquivalentTo(new[] { "schoolId", "branchId", "vehicleId", "effectiveAt" })
        );
        Assert.That(message.AggregateVersion, Is.EqualTo(2));
        await using (var scope = Env.Factory.Services.CreateAsyncScope())
        {
            var queue = scope.ServiceProvider.GetRequiredService<IWorkQueueRepository>();
            Assert.That(
                await queue.ListDueOutboxMessagesAsync(25, default),
                Does.Contain(new WorkItem(Env.School, message.MessageId))
            );
            Assert.That((await queue.GetHealthAsync(default)).PendingOutbox, Is.GreaterThanOrEqualTo(1));
        }
        Assert.That(
            (await db.Set<VehicleOperation>().CountAsync(x => x.VehicleId == created.Resource.VehicleId)),
            Is.EqualTo(2)
        );
    }

    [Test]
    public async Task Block_first_deactivation_and_active_first_reactivation_are_durable()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));
        using (var edit = await ReplaceTeachersAsync(id, [Guid.NewGuid()]))
        {
            Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        }

        var stop = await ChangeAsync(id, StateChangeType.Deactivate);
        await ProcessAsync(stop);
        await ProcessAsync(stop);
        Assert.That((await OperationAsync(stop)).Status, Is.EqualTo(SagaStatus.SchedulingBlocked));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));
        await FinishAsync(stop);
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Inactive));
        using (var edit = await ReplaceCategoriesAsync(id, ["BE"]))
        {
            Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.OK), await edit.Content.ReadAsStringAsync());
        }

        var restart = await ChangeAsync(id, StateChangeType.Reactivate);
        await ProcessAsync(restart);
        await ProcessAsync(restart);
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));
        Assert.That(Env.Dependencies.Releases, Is.EqualTo(releasesBefore));
        Assert.That((await OperationAsync(restart)).Status, Is.EqualTo(SagaStatus.ReleasingBlock));
        await FinishAsync(restart);
        Assert.That(Env.Dependencies.Releases, Is.EqualTo(releasesBefore + 1));
        await using var db = Env.Database.OwnerDb();
        Assert.That(await db.Set<OutboxMessage>().CountAsync(x => x.VehicleId == id), Is.EqualTo(3));
    }

    [Test]
    public async Task Deterministic_booking_conflict_rejects_before_vehicle_change()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        Env.Dependencies.SchedulingRejectsBlocks = true;
        var stop = await ChangeAsync(id, StateChangeType.Deactivate);
        await FinishAsync(stop);

        var operation = await OperationAsync(stop);
        Assert.That(operation.Status, Is.EqualTo(SagaStatus.Rejected));
        Assert.That(operation.ErrorCode, Is.EqualTo("FUTURE_LESSONS_EXIST"));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));
    }

    [Test]
    public async Task Edits_of_an_inactive_vehicle_verify_the_block_inside_the_vehicle_school()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        await FinishAsync(await ChangeAsync(id, StateChangeType.Deactivate));

        using var changed = await ReplaceCategoriesAsync(id, ["BE"]);

        Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK), await changed.Content.ReadAsStringAsync());
        var body = (await changed.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
        Assert.That(body.Resource.Categories, Is.EqualTo(new[] { "BE" }));
    }

    [Test]
    public async Task Saga_replay_returns_same_operation_and_pending_prevents_edits()
    {
        var id = await CreateVehicleAsync();
        var request = new StateChangeRequest(StateChangeType.Reactivate, 1, "Planned test change");
        var path = $"/api/v1/vehicles/{id}/state-change-operations?schoolId={Env.School}";
        var key = Guid.NewGuid().ToString("D");
        using var first = await Send(HttpMethod.Post, path, request, key);
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), await first.Content.ReadAsStringAsync());
        var accepted = (await first.Content.ReadFromJsonAsync<StateChangeResponse>(StoredJson.Options))!;

        using var replay = await Send(HttpMethod.Post, path, request, key);
        Assert.That(replay.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        Assert.That(
            (await replay.Content.ReadFromJsonAsync<StateChangeResponse>(StoredJson.Options))!.OperationId,
            Is.EqualTo(accepted.OperationId)
        );
        using var read = await Send(HttpMethod.Get, first.Headers.Location!.ToString());
        Assert.That(
            (await read.Content.ReadFromJsonAsync<StateChangeResponse>(StoredJson.Options))!.Status,
            Is.EqualTo(SagaStatus.Pending)
        );
        using (var categories = await ReplaceCategoriesAsync(id, ["BE"]))
        {
            Assert.That(categories.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        }

        using (
            var update = await Send(
                HttpMethod.Patch,
                $"{Collection}/{id}",
                new UpdateVehicleRequest(1, "LT", "TEST123", "Test", "Model", 2020, Transmission.Manual),
                Guid.NewGuid().ToString("D")
            )
        )
        {
            Assert.That(update.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        }

        using (var second = await Send(HttpMethod.Post, path, request, Guid.NewGuid().ToString("D")))
        {
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        }

        await FinishAsync(accepted.OperationId);

        using var finished = await Send(HttpMethod.Post, path, request, key);
        Assert.That(finished.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(
            (await finished.Content.ReadFromJsonAsync<StateChangeResponse>(StoredJson.Options))!.Status,
            Is.EqualTo(SagaStatus.Completed)
        );
    }

    [Test]
    public async Task An_imported_inactive_row_is_not_assumed_to_have_never_been_bookable()
    {
        var id = Guid.NewGuid();
        await TestDatabase.ExecuteAsync(
            Env.Database.OwnerConnection,
            $"""
            INSERT INTO vehicle(vehicle_id,school_id,branch_id,registration_country_code,registration_number,manufacturer,model,manufacture_year,transmission,status,revision,created_at,updated_at)
            VALUES('{id}','{Env.School}','{Env.Branch}','LT','IMP{id.ToString("N")[
                ..12
            ].ToUpperInvariant()}','Imported','Vehicle',2020,'Manual','Inactive',1,clock_timestamp(),clock_timestamp());
            INSERT INTO vehicle_supported_category(vehicle_id,school_id,category_code) VALUES('{id}','{Env.School}','B');
            """
        );

        using var edit = await ReplaceCategoriesAsync(id, ["BE"]);
        Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        using var change = await Send(
            HttpMethod.Post,
            $"/api/v1/vehicles/{id}/state-change-operations?schoolId={Env.School}",
            new StateChangeRequest(StateChangeType.Reactivate, 1, "Planned test change"),
            Guid.NewGuid().ToString("D")
        );
        Assert.That(change.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        Assert.That(
            await TestDatabase.ScalarAsync(
                Env.Database.OwnerConnection,
                $"SELECT count(*) FROM vehicle_state_change_operation WHERE vehicle_id='{id}'"
            ),
            Is.EqualTo("0")
        );
    }
}
