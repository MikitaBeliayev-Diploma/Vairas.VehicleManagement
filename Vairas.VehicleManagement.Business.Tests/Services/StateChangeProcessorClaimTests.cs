namespace Vairas.VehicleManagement.Business.Tests.Services;

/// <summary>Taking an operation for one worker, and the steps that only move it on.</summary>
[TestFixture, Category("Unit")]
public sealed class StateChangeProcessorClaimTests : StateChangeProcessorTestBase
{
    [Test]
    public async Task Nothing_is_claimed_while_Scheduling_is_not_connected()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Pending);
        Scheduling.SetupGet(x => x.Enabled).Returns(false);

        var processed = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(processed, Is.False);
            Assert.That(Transactions, Is.Empty);
            Assert.That(operation.Attempts, Is.Zero);
        });
    }

    [Test]
    public async Task Unknown_operation_is_not_claimed()
    {
        var processed = await Processor.ProcessAsync(new WorkItem(School, Guid.NewGuid()), default);

        Assert.That(processed, Is.False);
        VerifyCommitted(Times.Never());
    }

    [TestCase(SagaStatus.Completed)]
    [TestCase(SagaStatus.Rejected)]
    public async Task Finished_operation_is_not_claimed(SagaStatus finished)
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), finished);

        var processed = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(processed, Is.False);
            Assert.That(operation.Status, Is.EqualTo(finished));
            Assert.That(operation.Attempts, Is.Zero);
            Assert.That(operation.LeaseToken, Is.Null);
        });
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task Operation_that_is_not_due_yet_is_not_claimed()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Deactivate,
            SagaStatus.NeedsRecovery,
            Admin,
            DatabaseNow,
            resumeStatus: SagaStatus.Blocking,
            nextAttemptAt: DatabaseNow.AddSeconds(1)
        );
        GivenStored(operation);

        var processed = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(processed, Is.False);
            Assert.That(operation.Attempts, Is.Zero);
            Assert.That(operation.LeaseToken, Is.Null);
        });
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task Operation_leased_by_another_worker_is_not_claimed()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Deactivate,
            SagaStatus.Pending,
            Admin,
            DatabaseNow,
            leaseUntil: DatabaseNow.AddSeconds(1)
        );
        GivenStored(operation);
        var lease = operation.LeaseToken;

        var processed = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(processed, Is.False);
            Assert.That(operation.LeaseToken, Is.EqualTo(lease));
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Pending));
            Assert.That(operation.Attempts, Is.Zero);
        });
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task Operation_whose_lease_ran_out_is_taken_over()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Deactivate,
            SagaStatus.Pending,
            Admin,
            DatabaseNow,
            attempts: 1,
            leaseUntil: DatabaseNow
        );
        GivenStored(operation);

        var processed = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(processed, Is.True);
            Assert.That(operation.Attempts, Is.EqualTo(2));
        });
        AssertMovedTo(operation, SagaStatus.Blocking);
    }

    [Test]
    public async Task Claim_takes_the_lease_for_two_minutes_and_counts_the_attempt()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Pending);
        Advance(TimeSpan.FromSeconds(10));
        (Guid? Token, DateTimeOffset? Until, int Attempts, DateTimeOffset UpdatedAt) claimed = default;
        AfterCommit(1, () =>
            claimed = (operation.LeaseToken, operation.LeaseUntil, operation.Attempts, operation.UpdatedAt)
        );

        var processed = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(processed, Is.True);
            Assert.That(claimed.Token, Is.Not.Null.And.Not.EqualTo(Guid.Empty));
            Assert.That(claimed.Until, Is.EqualTo(DatabaseNow.AddMinutes(2)));
            Assert.That(claimed.Attempts, Is.EqualTo(1));
            Assert.That(claimed.UpdatedAt, Is.EqualTo(DatabaseNow));
            // The claim and the step are two separate writing transactions of the school.
            Assert.That(Transactions, Is.EqualTo(new[] { (School, true), (School, true) }));
        });
        VerifyCommitted(Times.Exactly(2));
    }

    [Test]
    public async Task Pending_deactivation_moves_to_blocking_the_vehicle()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Pending);

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Blocking);
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
        Scheduling.Verify(
            x => x.BlockAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Test]
    public async Task Pending_reactivation_moves_straight_to_applying_the_vehicle_state()
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.Pending, blocked: true);

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.ApplyingVehicleState);
        AssertVehicleUntouched(vehicle, VehicleStatus.Inactive);
    }

    [Test]
    public async Task Blocked_deactivation_moves_to_applying_the_vehicle_state()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.SchedulingBlocked, blocked: true);
        var blockId = operation.BlockId;

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.ApplyingVehicleState);
        Assert.That(operation.BlockId, Is.EqualTo(blockId));
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
    }

    [Test]
    public async Task Operation_in_recovery_resumes_at_the_step_that_failed_and_drops_the_error_code()
    {
        var operation = GivenDeactivation(
            GivenVehicle(VehicleStatus.Active),
            SagaStatus.NeedsRecovery,
            blocked: true,
            resumeStatus: SagaStatus.SchedulingBlocked,
            errorCode: StateChangeFailureCodes.DependencyUnavailable
        );

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.ApplyingVehicleState);
        Assert.That(operation.ErrorCode, Is.Null);
    }

    [Test]
    public async Task Step_is_not_stored_when_another_worker_took_the_operation_over()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Pending);
        GivenLeaseLostAfterTheClaim(operation);

        var processed = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(processed, Is.True);
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Pending));
            Assert.That(operation.LeaseToken, Is.Not.Null);
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Step_is_not_stored_when_the_lease_ran_out_in_the_meantime()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Pending);
        AfterCommit(1, () => DatabaseNow = DatabaseNow.AddMinutes(2));

        await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Pending));
            Assert.That(operation.LeaseToken, Is.Not.Null);
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Step_the_service_does_not_know_is_left_for_recovery()
    {
        var operation = GivenDeactivation(
            GivenVehicle(VehicleStatus.Active),
            SagaStatus.NeedsRecovery,
            resumeStatus: SagaStatus.NeedsRecovery
        );

        var processed = await Process(operation);

        Assert.That(processed, Is.True);
        AssertLeftForRecovery(operation, SagaStatus.NeedsRecovery, StateChangeFailureCodes.DependencyUnavailable);
    }

    [Test]
    public void Operation_that_disappeared_after_the_claim_fails_the_run()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = TestData.StateChange(vehicle, StateChangeType.Deactivate, SagaStatus.Pending, Admin, Start);
        StateChanges
            .SetupSequence(x => x.FindAsync(School, operation.OperationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(operation)
            .ReturnsAsync((StateChangeOperation?)null)
            .ReturnsAsync((StateChangeOperation?)null);

        Assert.ThrowsAsync<NotFoundException>(() => Process(operation));

        VerifyCommitted(Times.Once());
    }

    [Test]
    public void Cancelled_run_stops_without_recording_a_failure()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Blocking);
        using var cancellation = new CancellationTokenSource();
        Scheduling
            .Setup(x => x.FindOutcomeAsync(School, operation.OperationId, It.IsAny<CancellationToken>()))
            .Callback(() => cancellation.Cancel())
            .ThrowsAsync(new OperationCanceledException());

        Assert.ThrowsAsync<OperationCanceledException>(() =>
            Processor.ProcessAsync(new WorkItem(School, operation.OperationId), cancellation.Token)
        );

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Blocking));
            Assert.That(operation.ErrorCode, Is.Null);
            // The lease stays until it runs out; then the step is repeated.
            Assert.That(operation.LeaseToken, Is.Not.Null);
        });
        VerifyCommitted(Times.Once());
    }
}
