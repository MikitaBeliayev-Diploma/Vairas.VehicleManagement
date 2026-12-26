namespace Vairas.VehicleManagement.Tests.Infrastructure;

/// <summary>
/// Everything an integration test talks to: the database, the neighbour services, the message broker and the
/// service under test itself.
/// </summary>
public sealed class TestEnvironment : IAsyncDisposable
{
    public TestDatabase Database { get; } = new();
    public DependencyServer Dependencies { get; } = new();
    public ServerLog ServerLog { get; } = new();

    /// <summary>The message broker. It is not a neighbour service with an HTTP API, so it is a mock.</summary>
    public Mock<IEventPublisher> Publisher { get; } = new();

    /// <summary>Identifiers of the messages the broker accepted, in the order they were published.</summary>
    public List<Guid> PublishedMessageIds { get; } = [];

    public TestApiFactory Factory { get; private set; } = null!;
    public HttpClient Client { get; private set; } = null!;
    public Guid School { get; private set; }
    public Guid Branch { get; private set; }

    /// <summary>The subject of the user token. User Management knows this identity as <see cref="Administrator"/>.</summary>
    public Guid Identity { get; private set; }

    /// <summary>The user profile of the school administrator who sends the requests.</summary>
    public Guid Administrator { get; private set; }

    /// <summary>
    /// The <c>Scheduling:Enabled</c> setting of the running service. The clients read it on every call, so a test
    /// can switch it without a second host.
    /// </summary>
    public bool SchedulingEnabled
    {
        get { return Factory.Services.GetRequiredService<IOptions<SchedulingOptions>>().Value.Enabled; }
        set { Factory.Services.GetRequiredService<IOptions<SchedulingOptions>>().Value.Enabled = value; }
    }

    public async Task StartAsync()
    {
        await Database.StartAsync();
        await Dependencies.StartAsync();
        Factory = new(Database.RuntimeConnection, Dependencies, ServerLog, Publisher.Object);
        Client = Factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
            }
        );
    }

    /// <summary>
    /// Prepares the next test: empty tables, neighbours that agree to everything, a working broker, Scheduling not
    /// connected (the default of the service) and a new school with a new administrator.
    /// </summary>
    public async Task ResetAsync()
    {
        await Database.ClearAsync();
        Dependencies.Reset();
        ServerLog.TakeAll();
        PublishedMessageIds.Clear();
        PublisherDelivers();
        SchedulingEnabled = false;
        School = Guid.NewGuid();
        Branch = Guid.NewGuid();
        Identity = Guid.NewGuid();
        Administrator = Guid.NewGuid();
        Dependencies.Users[Identity] = Administrator;
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token());
    }

    /// <summary>
    /// A token of the administrator, or of a workload client when <paramref name="workload"/> is set.
    /// </summary>
    public string Token(
        bool workload = false,
        string? audience = null,
        string scope = "vehicles.eligibility.read",
        string client = "scheduling"
    )
    {
        return Dependencies.Token(
            workload ? client : Identity.ToString("D"),
            audience ?? (workload ? "vairas-vehicle-management-internal" : "vairas-vehicle-management"),
            scope
        );
    }

    /// <summary>From now on the broker accepts every message.</summary>
    public void PublisherDelivers()
    {
        Publisher.Reset();
        Publisher
            .Setup(x => x.PublishAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((message, _) => PublishedMessageIds.Add(message.MessageId))
            .Returns(Task.CompletedTask);
    }

    /// <summary>From now on the broker refuses every message.</summary>
    public void PublisherFails()
    {
        Publisher.Reset();
        Publisher
            .Setup(x => x.PublishAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Throws(new IOException("synthetic broker outage"));
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }

        await Dependencies.DisposeAsync();
        await Database.DisposeAsync();
    }
}
