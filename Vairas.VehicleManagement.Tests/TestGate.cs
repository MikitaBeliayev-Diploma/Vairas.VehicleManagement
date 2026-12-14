namespace Vairas.VehicleManagement.Tests;

public sealed class TestGate : ISchedulingBlockClient
{
    public bool Enabled { get; set; } = true;
    public bool Reject { get; set; }
    public bool ThrowAfterBlock { get; set; }
    public bool Unavailable { get; set; }
    public bool BadRelease { get; set; }
    public int Blocks { get; private set; }
    public int Releases { get; private set; }
    public Dictionary<Guid, BlockResult> Outcomes { get; } = [];
    public List<string> ReleaseReasons { get; } = [];

    // Like Scheduling, an outcome is only visible inside the school that owns the command.
    private readonly Dictionary<Guid, Guid> schools = [];

    public Task<BlockResult?> FindOutcomeAsync(Guid school, Guid operation, CancellationToken ct)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException();
        }

        return Task.FromResult(
            schools.GetValueOrDefault(operation) == school ? Outcomes.GetValueOrDefault(operation) : null
        );
    }

    public Task<BlockResult> BlockAsync(Guid school, Guid operation, Guid vehicle, CancellationToken ct)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException();
        }

        Blocks++;
        var result = new BlockResult(
            operation,
            vehicle,
            Reject ? "Rejected" : "Active",
            Reject ? null : Guid.NewGuid(),
            Reject ? "FUTURE_LESSONS_EXIST" : null
        );
        Outcomes[operation] = result;
        schools[operation] = school;
        if (ThrowAfterBlock)
        {
            ThrowAfterBlock = false;
            throw new ServiceUnavailableException();
        }
        return Task.FromResult(result);
    }

    public Task<BlockResult> ReleaseAsync(
        Guid school,
        Guid block,
        Guid owningOperation,
        Guid releaseOperation,
        string reason,
        CancellationToken ct
    )
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException();
        }

        if (schools.GetValueOrDefault(owningOperation) != school)
        {
            throw new NotFoundException();
        }

        Releases++;
        ReleaseReasons.Add(reason);
        var previous = Outcomes[owningOperation];
        var result = new BlockResult(
            releaseOperation,
            previous.VehicleId,
            BadRelease ? "Active" : "Released",
            block,
            null
        );
        Outcomes[owningOperation] = previous with { Status = "Released" };
        return Task.FromResult(result);
    }
}
