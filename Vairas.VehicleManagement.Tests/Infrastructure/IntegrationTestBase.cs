namespace Vairas.VehicleManagement.Tests.Infrastructure;

/// <summary>
/// An integration test calls the API over HTTP against the shared PostgreSQL database. Every test starts from
/// empty tables, neighbour services that agree to everything and a new school with a new administrator.
/// Scheduling is not connected unless the test connects it.
/// </summary>
public abstract class IntegrationTestBase
{
    protected TestEnvironment Env { get; private set; } = null!;

    protected string Collection
    {
        get { return $"/api/v1/schools/{Env.School}/vehicles"; }
    }

    [OneTimeSetUp]
    public async Task Start()
    {
        Env = await SharedTestEnvironment.GetAsync();
    }

    [SetUp]
    public Task Reset()
    {
        return Env.ResetAsync();
    }

    [TearDown]
    public void ShowServerLog()
    {
        Env.ServerLog.WriteIfTestFailed();
    }

    protected async Task<HttpResponseMessage> Send(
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

        request.Headers.Add("X-Correlation-ID", "integration-vehicle");
        return await Env.Client.SendAsync(request);
    }

    /// <summary>A request for a new vehicle of category B with a registration number no other test uses.</summary>
    protected CreateVehicleRequest NewVehicleRequest()
    {
        return new(
            Env.Branch,
            "LT",
            "TEST" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            "Synthetic",
            "Vehicle",
            2020,
            Transmission.Manual,
            ["B"]
        );
    }

    /// <summary>Creates a vehicle and returns the whole answer: the vehicle and the receipt of the operation.</summary>
    protected async Task<MutationResponse> CreateVehicleWithReceiptAsync()
    {
        using var response = await Send(HttpMethod.Post, Collection, NewVehicleRequest(), Guid.NewGuid().ToString("D"));
        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.Created),
            await response.Content.ReadAsStringAsync()
        );
        return (await response.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
    }

    protected async Task<Guid> CreateVehicleAsync()
    {
        return (await CreateVehicleWithReceiptAsync()).Resource.VehicleId;
    }

    /// <summary>Requests a state change against the current revision and returns the accepted operation.</summary>
    protected async Task<Guid> ChangeAsync(Guid vehicle, StateChangeType type)
    {
        var revision = (await VehicleAsync(vehicle)).Revision;
        using var response = await Send(
            HttpMethod.Post,
            $"/api/v1/vehicles/{vehicle}/state-change-operations?schoolId={Env.School}",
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

    protected async Task<HttpResponseMessage> ReplaceCategoriesAsync(Guid vehicle, string[] categories)
    {
        var revision = (await VehicleAsync(vehicle)).Revision;
        return await Send(
            HttpMethod.Put,
            $"{Collection}/{vehicle}/categories",
            new ReplaceCategoriesRequest(revision, categories),
            Guid.NewGuid().ToString("D")
        );
    }

    protected async Task<HttpResponseMessage> ReplaceTeachersAsync(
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

    protected async Task<bool> EligibleAsync(Guid vehicle, Guid teacher)
    {
        using var response = await Send(
            HttpMethod.Get,
            $"/internal/v1/vehicles/{vehicle}/eligibility?schoolId={Env.School}&branchId={Env.Branch}&teacherId={teacher}&category=B",
            token: Env.Token(true)
        );
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<VehicleEligibilityResponse>(StoredJson.Options))!.Eligible;
    }

    /// <summary>Runs one step of the processor, as the background worker does for a due operation.</summary>
    protected async Task<bool> ProcessAsync(Guid operation, bool makeDue = true)
    {
        if (makeDue)
        {
            // A failed step is retried after a back-off; the test does not wait for it.
            await TestDatabase.ExecuteAsync(
                Env.Database.OwnerConnection,
                $"UPDATE vehicle_state_change_operation SET next_attempt_at=clock_timestamp()-interval '1 second' WHERE operation_id='{operation}' AND status NOT IN ('Completed','Rejected')"
            );
        }

        await using var scope = Env.Factory.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<IStateChangeProcessor>()
            .ProcessAsync(new(Env.School, operation), default);
    }

    protected async Task FinishAsync(Guid operation)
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

    protected async Task<bool> DispatchAsync(Guid message)
    {
        await using var scope = Env.Factory.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<IOutboxDispatcher>()
            .DispatchAsync(new(Env.School, message), default);
    }

    protected async Task<Vehicle> VehicleAsync(Guid vehicle)
    {
        await using var db = Env.Database.OwnerDb();
        return await db.Set<Vehicle>().AsNoTracking().SingleAsync(x => x.VehicleId == vehicle);
    }

    protected async Task<StateChangeOperation> OperationAsync(Guid operation)
    {
        await using var db = Env.Database.OwnerDb();
        return await db.Set<StateChangeOperation>().AsNoTracking().SingleAsync(x => x.OperationId == operation);
    }

    protected async Task<OutboxMessage> OutboxAsync(Guid message)
    {
        await using var db = Env.Database.OwnerDb();
        return await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(x => x.MessageId == message);
    }
}
