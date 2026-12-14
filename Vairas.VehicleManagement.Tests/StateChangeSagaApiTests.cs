namespace Vairas.VehicleManagement.Tests;

/// <summary>
/// Whole chains of the vehicle state change: the API accepts the request, the processor runs the steps one by one,
/// and every step is stored in PostgreSQL. Scheduling, School Management and User Management are doubles.
/// </summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class StateChangeSagaApiTests
{
    private PostgresEnvironment env = null!;
    private int blocksBefore;
    private int releasesBefore;

    private string Collection => $"/api/v1/schools/{env.School}/vehicles";

    [OneTimeSetUp]
    public async Task Start()
    {
        env = new();
        await env.StartAsync();
    }

    [OneTimeTearDown]
    public async Task Stop()
    {
        if (env is not null)
        {
            await env.DisposeAsync();
        }
    }

    [TearDown]
    public void ShowServerLog()
    {
        env.ServerLog.WriteIfTestFailed();
    }

    [SetUp]
    public void Reset()
    {
        // The school double answers with an authority valid for 30 seconds from this clock.
        env.Clock.Now = DateTimeOffset.UtcNow;
        env.Authority.Allowed = true;
        env.Authority.Expired = false;
        env.Authority.Alter = null;
        env.Authority.Memberships.Clear();
        env.Gate.Enabled = true;
        env.Gate.Reject = false;
        env.Gate.ThrowAfterBlock = false;
        env.Gate.Unavailable = false;
        env.Gate.BadRelease = false;
        env.Gate.ReleaseReasons.Clear();
        env.Users.Inactive.Clear();
        env.Users.BrokenBinding = false;
        env.Publisher.Fail = false;
        env.Publisher.Sent.Clear();
        blocksBefore = env.Gate.Blocks;
        releasesBefore = env.Gate.Releases;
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
        Assert.That(env.Gate.Releases, Is.EqualTo(releasesBefore));
        Assert.That((await OperationAsync(restart)).Status, Is.EqualTo(SagaStatus.ReleasingBlock));
        await FinishAsync(restart);
        Assert.That(env.Gate.Releases, Is.EqualTo(releasesBefore + 1));
        await using var db = env.Db(true);
        Assert.That(await db.Set<OutboxMessage>().CountAsync(x => x.VehicleId == id), Is.EqualTo(3));
    }

    [Test]
    public async Task Deterministic_booking_conflict_rejects_before_vehicle_change()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        env.Gate.Reject = true;
        var stop = await ChangeAsync(id, StateChangeType.Deactivate);
        await FinishAsync(stop);

        var operation = await OperationAsync(stop);
        Assert.That(operation.Status, Is.EqualTo(SagaStatus.Rejected));
        Assert.That(operation.ErrorCode, Is.EqualTo("FUTURE_LESSONS_EXIST"));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));
    }

    [Test]
    public async Task Timeout_after_remote_commit_recovers_the_existing_block_without_duplication()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        env.Gate.ThrowAfterBlock = true;
        var stop = await ChangeAsync(id, StateChangeType.Deactivate);
        await ProcessAsync(stop);
        await ProcessAsync(stop);
        Assert.That((await OperationAsync(stop)).Status, Is.EqualTo(SagaStatus.NeedsRecovery));
        Assert.That(env.Gate.Releases, Is.EqualTo(releasesBefore));

        await FinishAsync(stop);

        Assert.That((await OperationAsync(stop)).Status, Is.EqualTo(SagaStatus.Completed));
        Assert.That(env.Gate.Blocks, Is.EqualTo(blocksBefore + 1));
        Assert.That(await ProcessAsync(stop), Is.False);
    }

    [Test]
    public async Task Uncertain_release_keeps_active_vehicle_blocked_and_recovers()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        await FinishAsync(await ChangeAsync(id, StateChangeType.Deactivate));
        var restart = await ChangeAsync(id, StateChangeType.Reactivate);
        await ProcessAsync(restart);
        await ProcessAsync(restart);
        env.Gate.Unavailable = true;
        await ProcessAsync(restart);
        Assert.That((await OperationAsync(restart)).Status, Is.EqualTo(SagaStatus.NeedsRecovery));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));

        env.Gate.Unavailable = false;
        await FinishAsync(restart);

        Assert.That((await OperationAsync(restart)).Status, Is.EqualTo(SagaStatus.Completed));
    }

    [Test]
    public async Task Deactivation_refused_after_the_block_gives_the_block_back_and_ends_rejected()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        var stop = await ChangeAsync(id, StateChangeType.Deactivate);
        await ProcessAsync(stop);
        await ProcessAsync(stop);
        Assert.That((await OperationAsync(stop)).Status, Is.EqualTo(SagaStatus.SchedulingBlocked));
        // The administrator is deactivated between the block and the vehicle change: no retry can succeed.
        env.Users.Inactive.Add(env.Administrator);
        await FinishAsync(stop);

        var refused = await OperationAsync(stop);
        Assert.That(refused.Status, Is.EqualTo(SagaStatus.Rejected));
        Assert.That(refused.ErrorCode, Is.EqualTo("ACCESS_DENIED"));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));
        Assert.That(env.Gate.ReleaseReasons, Is.EqualTo(new[] { "CompensateFailedTransition" }));
        Assert.That(env.Gate.Outcomes[stop].Status, Is.EqualTo("Released"));
        Assert.That(await ProcessAsync(stop), Is.False);

        // The vehicle is usable again: a later deactivation by an active administrator completes.
        env.Users.Inactive.Clear();
        var again = await ChangeAsync(id, StateChangeType.Deactivate);
        await FinishAsync(again);
        Assert.That((await OperationAsync(again)).Status, Is.EqualTo(SagaStatus.Completed));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Inactive));
    }

    [Test]
    public async Task Interrupted_compensation_is_retried_and_keeps_the_original_reason()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        var stop = await ChangeAsync(id, StateChangeType.Deactivate);
        await ProcessAsync(stop);
        await ProcessAsync(stop);
        env.Authority.Allowed = false;
        await ProcessAsync(stop);
        await ProcessAsync(stop);
        Assert.That((await OperationAsync(stop)).Status, Is.EqualTo(SagaStatus.ReleasingBlock));
        Assert.That(env.Gate.Releases, Is.EqualTo(releasesBefore));

        env.Gate.Unavailable = true;
        await ProcessAsync(stop);
        var interrupted = await OperationAsync(stop);
        Assert.That(interrupted.Status, Is.EqualTo(SagaStatus.NeedsRecovery));
        Assert.That(interrupted.ErrorCode, Is.EqualTo("ACCESS_DENIED"));

        env.Gate.Unavailable = false;
        await FinishAsync(stop);

        var finished = await OperationAsync(stop);
        Assert.That(finished.Status, Is.EqualTo(SagaStatus.Rejected));
        Assert.That(finished.ErrorCode, Is.EqualTo("ACCESS_DENIED"));
        Assert.That(env.Gate.Releases, Is.EqualTo(releasesBefore + 1));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));
    }

    [Test]
    public async Task Reactivation_refused_for_good_is_rejected_and_keeps_the_inactive_vehicle_blocked()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        var stop = await ChangeAsync(id, StateChangeType.Deactivate);
        await FinishAsync(stop);
        var restart = await ChangeAsync(id, StateChangeType.Reactivate);
        env.Authority.Allowed = false;
        await FinishAsync(restart);

        Assert.That((await OperationAsync(restart)).Status, Is.EqualTo(SagaStatus.Rejected));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Inactive));
        Assert.That(env.Gate.Releases, Is.EqualTo(releasesBefore));
        Assert.That(env.Gate.Outcomes[stop].Status, Is.EqualTo("Active"));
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
        var path = $"/api/v1/vehicles/{id}/state-change-operations?schoolId={env.School}";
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
    public async Task Expired_or_taken_worker_lease_is_not_executed()
    {
        var id = await CreateVehicleAsync();
        var operation = await ChangeAsync(id, StateChangeType.Reactivate);
        await PostgresEnvironment.Sql(
            env.OwnerConnection,
            $"UPDATE vehicle_state_change_operation SET lease_token=gen_random_uuid(),lease_until=clock_timestamp()+interval '1 minute' WHERE operation_id='{operation}'"
        );
        Assert.That(await ProcessAsync(operation, makeDue: false), Is.False);
        Assert.That(await ProcessAsync(Guid.NewGuid(), makeDue: false), Is.False);

        await PostgresEnvironment.Sql(
            env.OwnerConnection,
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
        await using (var db = env.Db(true))
        {
            message = (await db.Set<OutboxMessage>().SingleAsync(x => x.VehicleId == id)).MessageId;
        }

        env.Publisher.Fail = true;
        await DispatchAsync(message);
        Assert.That((await OutboxAsync(message)).PublishedAt, Is.Null);
        Assert.That(await DispatchAsync(message), Is.False);

        await PostgresEnvironment.Sql(
            env.OwnerConnection,
            $"UPDATE outbox_message SET next_attempt_at=clock_timestamp()-interval '1 second' WHERE message_id='{message}'"
        );
        env.Publisher.Fail = false;
        await DispatchAsync(message);

        Assert.That(env.Publisher.Sent, Is.EqualTo(new[] { message }));
        Assert.That((await OutboxAsync(message)).PublishedAt, Is.Not.Null);
        Assert.That(await DispatchAsync(message), Is.False);
        Assert.That(await DispatchAsync(Guid.NewGuid()), Is.False);
        Assert.That(
            await PostgresEnvironment.Scalar(
                env.OwnerConnection,
                $"SELECT count(*) FROM vm_due_work(true,100) WHERE item_id='{message}'"
            ),
            Is.EqualTo("0")
        );
    }

    [Test]
    public async Task Assignments_bind_exact_membership_and_require_explicit_reassignment_after_rejoin()
    {
        var id = await CreateVehicleAsync();
        var teacher = Guid.NewGuid();
        var membership = Guid.NewGuid();
        env.Authority.Memberships[teacher] = membership;
        var key = Guid.NewGuid().ToString("D");
        using var assigned = await ReplaceTeachersAsync(id, [teacher], key, 1);
        Assert.That(assigned.StatusCode, Is.EqualTo(HttpStatusCode.OK), await assigned.Content.ReadAsStringAsync());
        var body = (await assigned.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
        Assert.That(body.Resource.TeacherAssignments.Single().SchoolMembershipId, Is.EqualTo(membership));
        using var replay = await ReplaceTeachersAsync(id, [teacher], key, 1);
        Assert.That((await replay.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!.Replayed, Is.True);

        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        Assert.That(await EligibleAsync(id, teacher), Is.True);

        env.Authority.Memberships[teacher] = Guid.NewGuid();
        Assert.That(await EligibleAsync(id, teacher), Is.False);
    }

    [Test]
    public async Task Assignment_replacement_updates_memberships_and_removes_only_requested_links()
    {
        var id = await CreateVehicleAsync();
        var teacher = Guid.NewGuid();
        using (var first = await ReplaceTeachersAsync(id, [teacher]))
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK), await first.Content.ReadAsStringAsync());
        }

        var next = Guid.NewGuid();
        env.Authority.Memberships[teacher] = next;
        using var second = await ReplaceTeachersAsync(id, [teacher]);
        var rebound = (await second.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
        Assert.That(rebound.Resource.TeacherAssignments.Single().SchoolMembershipId, Is.EqualTo(next));

        using var third = await ReplaceTeachersAsync(id, []);
        var emptied = (await third.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
        Assert.That(emptied.Resource.TeacherAssignments, Is.Empty);
        Assert.That(emptied.Resource.Revision, Is.EqualTo(4));
    }

    [Test]
    public async Task Eligibility_does_not_admit_pending_status_changes_or_inactive_users()
    {
        var id = await CreateVehicleAsync();
        var teacher = Guid.NewGuid();
        using (var assigned = await ReplaceTeachersAsync(id, [teacher]))
        {
            Assert.That(assigned.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        Assert.That(await EligibleAsync(id, teacher), Is.True);

        env.Users.Inactive.Add(teacher);
        Assert.That(await EligibleAsync(id, teacher), Is.False);

        env.Users.Inactive.Clear();
        await ChangeAsync(id, StateChangeType.Deactivate);
        Assert.That(await EligibleAsync(id, teacher), Is.False);
    }

    [Test]
    public async Task Pagination_is_bounded_and_tenant_scoped()
    {
        var created = new[] { await CreateVehicleAsync(), await CreateVehicleAsync() };
        var seen = new List<Guid>();
        Guid? cursor = null;
        for (var page = 0; page < 200; page++)
        {
            using var response = await Send(
                HttpMethod.Get,
                Collection + "?limit=1" + (cursor is null ? "" : "&after=" + cursor)
            );
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var body = (await response.Content.ReadFromJsonAsync<VehicleListResponse>(StoredJson.Options))!;
            Assert.That(body.Items, Has.Count.EqualTo(1));
            seen.Add(body.Items[0].VehicleId);
            cursor = body.NextCursor;
            if (cursor is null)
            {
                break;
            }
        }

        Assert.That(cursor, Is.Null, "The last page has no cursor.");
        Assert.That(seen, Is.Unique);
        Assert.That(seen, Is.Ordered);
        Assert.That(seen, Is.SupersetOf(created));

        using var foreign = await Send(HttpMethod.Get, $"/api/v1/schools/{Guid.NewGuid()}/vehicles");
        Assert.That(
            (await foreign.Content.ReadFromJsonAsync<VehicleListResponse>(StoredJson.Options))!.Items,
            Is.Empty
        );
        using var unbounded = await Send(HttpMethod.Get, Collection + "?limit=0");
        Assert.That(unbounded.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using var missing = await Send(HttpMethod.Get, $"{Collection}/{Guid.NewGuid()}");
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task An_imported_inactive_row_is_not_assumed_to_have_never_been_bookable()
    {
        var id = Guid.NewGuid();
        await PostgresEnvironment.Sql(
            env.OwnerConnection,
            $"""
            INSERT INTO vehicle(vehicle_id,school_id,branch_id,registration_country_code,registration_number,manufacturer,model,manufacture_year,transmission,status,revision,created_at,updated_at)
            VALUES('{id}','{env.School}','{env.Branch}','LT','IMP{id.ToString("N")[
                ..12
            ].ToUpperInvariant()}','Imported','Vehicle',2020,'Manual','Inactive',1,clock_timestamp(),clock_timestamp());
            INSERT INTO vehicle_supported_category(vehicle_id,school_id,category_code) VALUES('{id}','{env.School}','B');
            """
        );

        using var edit = await ReplaceCategoriesAsync(id, ["BE"]);
        Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        using var change = await Send(
            HttpMethod.Post,
            $"/api/v1/vehicles/{id}/state-change-operations?schoolId={env.School}",
            new StateChangeRequest(StateChangeType.Reactivate, 1, "Planned test change"),
            Guid.NewGuid().ToString("D")
        );
        Assert.That(change.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        Assert.That(
            await PostgresEnvironment.Scalar(
                env.OwnerConnection,
                $"SELECT count(*) FROM vehicle_state_change_operation WHERE vehicle_id='{id}'"
            ),
            Is.EqualTo("0")
        );
    }

    private async Task<HttpResponseMessage> Send(
        HttpMethod method,
        string path,
        object? body = null,
        string? key = null,
        string? token = null
    )
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: StoredJson.Options);
        }

        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        request.Headers.Add("X-Correlation-ID", "integration-vehicle-saga");
        return await env.Client.SendAsync(request);
    }

    private async Task<Guid> CreateVehicleAsync()
    {
        var request = new CreateVehicleRequest(
            env.Branch,
            "LT",
            "SAGA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            "Synthetic",
            "Vehicle",
            2020,
            Transmission.Manual,
            ["B"]
        );
        using var response = await Send(HttpMethod.Post, Collection, request, Guid.NewGuid().ToString("D"));
        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.Created),
            await response.Content.ReadAsStringAsync()
        );
        return (await response.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!.Resource.VehicleId;
    }

    /// <summary>Requests a state change against the current revision and returns the accepted operation.</summary>
    private async Task<Guid> ChangeAsync(Guid vehicle, StateChangeType type)
    {
        var revision = (await VehicleAsync(vehicle)).Revision;
        using var response = await Send(
            HttpMethod.Post,
            $"/api/v1/vehicles/{vehicle}/state-change-operations?schoolId={env.School}",
            new StateChangeRequest(type, revision, "Planned test change"),
            Guid.NewGuid().ToString("D")
        );
        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.Accepted),
            await response.Content.ReadAsStringAsync()
        );
        return (await response.Content.ReadFromJsonAsync<StateChangeResponse>(StoredJson.Options))!.OperationId;
    }

    private async Task<HttpResponseMessage> ReplaceCategoriesAsync(Guid vehicle, string[] categories)
    {
        var revision = (await VehicleAsync(vehicle)).Revision;
        return await Send(
            HttpMethod.Put,
            $"{Collection}/{vehicle}/categories",
            new ReplaceCategoriesRequest(revision, categories),
            Guid.NewGuid().ToString("D")
        );
    }

    private async Task<HttpResponseMessage> ReplaceTeachersAsync(
        Guid vehicle,
        Guid[] teachers,
        string? key = null,
        long? revision = null
    )
    {
        revision ??= (await VehicleAsync(vehicle)).Revision;
        return await Send(
            HttpMethod.Put,
            $"{Collection}/{vehicle}/teacher-assignments",
            new ReplaceTeacherAssignmentsRequest(revision.Value, teachers),
            key ?? Guid.NewGuid().ToString("D")
        );
    }

    private async Task<bool> EligibleAsync(Guid vehicle, Guid teacher)
    {
        using var response = await Send(
            HttpMethod.Get,
            $"/internal/v1/vehicles/{vehicle}/eligibility?schoolId={env.School}&branchId={env.Branch}&teacherId={teacher}&category=B",
            token: env.Token(true)
        );
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<VehicleEligibilityResponse>(StoredJson.Options))!.Eligible;
    }

    /// <summary>Runs one step of the processor, as the background worker does for a due operation.</summary>
    private async Task<bool> ProcessAsync(Guid operation, bool makeDue = true)
    {
        if (makeDue)
        {
            // A failed step is retried after a back-off; the test does not wait for it.
            await PostgresEnvironment.Sql(
                env.OwnerConnection,
                $"UPDATE vehicle_state_change_operation SET next_attempt_at=clock_timestamp()-interval '1 second' WHERE operation_id='{operation}' AND status NOT IN ('Completed','Rejected')"
            );
        }

        await using var scope = env.Factory.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<IStateChangeProcessor>()
            .ProcessAsync(new(env.School, operation), default);
    }

    private async Task FinishAsync(Guid operation)
    {
        for (var step = 0; step < 10; step++)
        {
            if ((await OperationAsync(operation)).Status is SagaStatus.Completed or SagaStatus.Rejected)
            {
                return;
            }

            await ProcessAsync(operation);
        }

        Assert.That(
            (await OperationAsync(operation)).Status,
            Is.AnyOf(SagaStatus.Completed, SagaStatus.Rejected),
            "The state change did not finish."
        );
    }

    private async Task<bool> DispatchAsync(Guid message)
    {
        await using var scope = env.Factory.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<IOutboxDispatcher>()
            .DispatchAsync(new(env.School, message), default);
    }

    private async Task<Vehicle> VehicleAsync(Guid vehicle)
    {
        await using var db = env.Db(true);
        return await db.Set<Vehicle>().AsNoTracking().SingleAsync(x => x.VehicleId == vehicle);
    }

    private async Task<StateChangeOperation> OperationAsync(Guid operation)
    {
        await using var db = env.Db(true);
        return await db.Set<StateChangeOperation>().AsNoTracking().SingleAsync(x => x.OperationId == operation);
    }

    private async Task<OutboxMessage> OutboxAsync(Guid message)
    {
        await using var db = env.Db(true);
        return await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(x => x.MessageId == message);
    }
}
