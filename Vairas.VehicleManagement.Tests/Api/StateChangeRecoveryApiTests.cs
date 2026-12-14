namespace Vairas.VehicleManagement.Tests.Api;

/// <summary>
/// State changes that are interrupted or refused half-way: a lost answer of Scheduling, an unavailable Scheduling,
/// an authority that is withdrawn between two steps. The operation must end in a state that matches what
/// Scheduling has stored.
/// </summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class StateChangeRecoveryApiTests : IntegrationTestBase
{
    private int blocksBefore;
    private int releasesBefore;

    [SetUp]
    public void ConnectScheduling()
    {
        Env.SchedulingEnabled = true;
        blocksBefore = Env.Dependencies.Blocks;
        releasesBefore = Env.Dependencies.Releases;
    }

    [Test]
    public async Task Timeout_after_remote_commit_recovers_the_existing_block_without_duplication()
    {
        var id = await CreateVehicleAsync();
        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        Env.Dependencies.SchedulingLosesNextBlockAnswer = true;
        var stop = await ChangeAsync(id, StateChangeType.Deactivate);
        await ProcessAsync(stop);
        await ProcessAsync(stop);
        Assert.That((await OperationAsync(stop)).Status, Is.EqualTo(SagaStatus.NeedsRecovery));
        Assert.That(Env.Dependencies.Releases, Is.EqualTo(releasesBefore));

        await FinishAsync(stop);

        Assert.That((await OperationAsync(stop)).Status, Is.EqualTo(SagaStatus.Completed));
        Assert.That(Env.Dependencies.Blocks, Is.EqualTo(blocksBefore + 1));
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
        Env.Dependencies.SchedulingUnavailable = true;
        await ProcessAsync(restart);
        Assert.That((await OperationAsync(restart)).Status, Is.EqualTo(SagaStatus.NeedsRecovery));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));

        Env.Dependencies.SchedulingUnavailable = false;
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
        Env.Dependencies.InactiveUsers.Add(Env.Administrator);
        await FinishAsync(stop);

        var refused = await OperationAsync(stop);
        Assert.That(refused.Status, Is.EqualTo(SagaStatus.Rejected));
        Assert.That(refused.ErrorCode, Is.EqualTo("ACCESS_DENIED"));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Active));
        Assert.That(Env.Dependencies.ReleaseReasons, Is.EqualTo(new[] { "CompensateFailedTransition" }));
        Assert.That(Env.Dependencies.BlockOutcomes[stop].Status, Is.EqualTo("Released"));
        Assert.That(await ProcessAsync(stop), Is.False);

        // The vehicle is usable again: a later deactivation by an active administrator completes.
        Env.Dependencies.InactiveUsers.Clear();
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
        Env.Dependencies.SchoolAllows = false;
        await ProcessAsync(stop);
        await ProcessAsync(stop);
        Assert.That((await OperationAsync(stop)).Status, Is.EqualTo(SagaStatus.ReleasingBlock));
        Assert.That(Env.Dependencies.Releases, Is.EqualTo(releasesBefore));

        Env.Dependencies.SchedulingUnavailable = true;
        await ProcessAsync(stop);
        var interrupted = await OperationAsync(stop);
        Assert.That(interrupted.Status, Is.EqualTo(SagaStatus.NeedsRecovery));
        Assert.That(interrupted.ErrorCode, Is.EqualTo("ACCESS_DENIED"));

        Env.Dependencies.SchedulingUnavailable = false;
        await FinishAsync(stop);

        var finished = await OperationAsync(stop);
        Assert.That(finished.Status, Is.EqualTo(SagaStatus.Rejected));
        Assert.That(finished.ErrorCode, Is.EqualTo("ACCESS_DENIED"));
        Assert.That(Env.Dependencies.Releases, Is.EqualTo(releasesBefore + 1));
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
        Env.Dependencies.SchoolAllows = false;
        await FinishAsync(restart);

        Assert.That((await OperationAsync(restart)).Status, Is.EqualTo(SagaStatus.Rejected));
        Assert.That((await VehicleAsync(id)).Status, Is.EqualTo(VehicleStatus.Inactive));
        Assert.That(Env.Dependencies.Releases, Is.EqualTo(releasesBefore));
        Assert.That(Env.Dependencies.BlockOutcomes[stop].Status, Is.EqualTo("Active"));
    }
}
