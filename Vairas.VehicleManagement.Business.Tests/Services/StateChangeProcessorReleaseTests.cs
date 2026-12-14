namespace Vairas.VehicleManagement.Business.Tests.Services;

/// <summary>
/// The step that gives a block back to Scheduling: the last step of a reactivation, and the compensation of a
/// deactivation that was refused after it had acquired its block.
/// </summary>
[TestFixture, Category("Unit")]
public sealed class StateChangeProcessorReleaseTests : StateChangeProcessorTestBase
{
    [Test]
    public async Task Reactivation_gives_the_block_back_and_completes()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active, revision: 2);
        var operation = GivenReactivation(vehicle, SagaStatus.ReleasingBlock, blocked: true);
        GivenRelease(operation, Released(operation));

        var processed = await Process(operation);

        Assert.That(processed, Is.True);
        AssertMovedTo(operation, SagaStatus.Completed);
        Assert.That(operation.ErrorCode, Is.Null);
        AssertVehicleUntouched(vehicle, VehicleStatus.Active, revision: 2);
        Scheduling.Verify(
            x =>
                x.ReleaseAsync(
                    School,
                    operation.BlockId!.Value,
                    operation.BlockOperationId!.Value,
                    operation.ReleaseOperationId,
                    BlockReleaseReasons.Reactivated,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [TestCase("not released")]
    [TestCase("other block")]
    [TestCase("other vehicle")]
    [TestCase("other operation")]
    public async Task Release_that_Scheduling_did_not_confirm_is_left_for_recovery(string wrong)
    {
        var vehicle = GivenVehicle(VehicleStatus.Active, revision: 2);
        var operation = GivenReactivation(vehicle, SagaStatus.ReleasingBlock, blocked: true);
        var confirmed = Released(operation);
        GivenRelease(
            operation,
            wrong switch
            {
                "not released" => confirmed with { Status = BlockStatuses.Active },
                "other block" => confirmed with { BlockId = Guid.NewGuid() },
                "other vehicle" => confirmed with { VehicleId = Guid.NewGuid() },
                _ => confirmed with { OperationId = Guid.NewGuid() },
            }
        );

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.ReleasingBlock, StateChangeFailureCodes.DependencyUnavailable);
        // The vehicle stays active; only the block is still to be given back.
        Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Active));
    }

    [Test]
    public async Task Release_is_repeated_with_the_same_release_operation_after_Scheduling_was_unreachable()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active, revision: 2);
        var operation = GivenReactivation(vehicle, SagaStatus.ReleasingBlock, blocked: true);
        var releaseOperationId = operation.ReleaseOperationId;
        Scheduling
            .SetupSequence(x =>
                x.ReleaseAsync(
                    School,
                    operation.BlockId!.Value,
                    operation.BlockOperationId!.Value,
                    releaseOperationId,
                    BlockReleaseReasons.Reactivated,
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new ServiceUnavailableException())
            .ReturnsAsync(Released(operation));

        await Process(operation);
        AssertLeftForRecovery(operation, SagaStatus.ReleasingBlock, StateChangeFailureCodes.DependencyUnavailable);
        Advance(TimeSpan.FromSeconds(310));
        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Completed);
        Assert.Multiple(() =>
        {
            Assert.That(operation.ErrorCode, Is.Null);
            Assert.That(operation.ReleaseOperationId, Is.EqualTo(releaseOperationId));
        });
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task Release_without_a_recorded_block_is_left_for_recovery(bool hasBlock, bool hasOwner)
    {
        var vehicle = GivenVehicle(VehicleStatus.Active, revision: 2);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Reactivate,
            SagaStatus.ReleasingBlock,
            Admin,
            DatabaseNow,
            blockId: hasBlock ? Guid.NewGuid() : null,
            blockOperationId: hasOwner ? Guid.NewGuid() : null
        );
        GivenStored(operation);

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.ReleasingBlock, StateChangeFailureCodes.DependencyUnavailable);
        VerifyNeverReleased();
    }

    [Test]
    public async Task Refused_deactivation_gives_its_block_back_and_ends_rejected_with_the_original_reason()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenCompensation(vehicle);
        GivenRelease(operation, Released(operation));

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Rejected);
        Assert.That(operation.ErrorCode, Is.EqualTo(StateChangeFailureCodes.AccessDenied));
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
        Scheduling.Verify(
            x =>
                x.ReleaseAsync(
                    School,
                    operation.BlockId!.Value,
                    operation.OperationId,
                    operation.ReleaseOperationId,
                    BlockReleaseReasons.CompensateFailedTransition,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Test]
    public async Task Deactivation_that_was_applied_after_all_keeps_its_block_and_completes()
    {
        // The vehicle is inactive: the change this operation asked for did happen.
        var vehicle = GivenVehicle(VehicleStatus.Inactive, revision: 2);
        var operation = GivenCompensation(vehicle);

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Completed);
        Assert.Multiple(() =>
        {
            Assert.That(operation.ErrorCode, Is.Null);
            Assert.That(operation.BlockId, Is.Not.Null);
            // The vehicle is looked at in a reading transaction between the claim and the result.
            Assert.That(Transactions.Select(x => x.Write), Is.EqualTo(new[] { true, false, true }));
        });
        VerifyNeverReleased();
    }

    [Test]
    public async Task Interrupted_compensation_keeps_the_reason_the_deactivation_was_refused_for()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenCompensation(vehicle);
        Scheduling
            .Setup(x =>
                x.ReleaseAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new ServiceUnavailableException());

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.ReleasingBlock, StateChangeFailureCodes.AccessDenied);
        Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Active));
    }

    [Test]
    public async Task Compensation_in_recovery_is_repeated_and_ends_rejected()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(
            vehicle,
            SagaStatus.NeedsRecovery,
            blocked: true,
            resumeStatus: SagaStatus.ReleasingBlock,
            errorCode: StateChangeFailureCodes.AccessDenied,
            attempts: 3
        );
        GivenRelease(operation, Released(operation));

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Rejected);
        Assert.That(operation.ErrorCode, Is.EqualTo(StateChangeFailureCodes.AccessDenied));
    }

    [Test]
    public async Task Compensation_for_a_vehicle_that_no_longer_exists_is_left_for_recovery()
    {
        var gone = TestData.Vehicle(School, Branch, VehicleStatus.Active);
        var operation = GivenCompensation(gone);

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.ReleasingBlock, StateChangeFailureCodes.AccessDenied);
        VerifyNeverReleased();
    }

    [Test]
    public async Task Release_result_is_not_stored_when_the_lease_was_lost_while_Scheduling_was_asked()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active, revision: 2);
        var operation = GivenReactivation(vehicle, SagaStatus.ReleasingBlock, blocked: true);
        GivenRelease(operation, Released(operation));
        GivenLeaseLostAfterTheClaim(operation);

        await Process(operation);

        Assert.That(operation.Status, Is.EqualTo(SagaStatus.ReleasingBlock));
        VerifyCommitted(Times.Once());
    }

    /// <summary>A deactivation that was refused for good after it had blocked the vehicle.</summary>
    private StateChangeOperation GivenCompensation(Vehicle vehicle)
    {
        return GivenDeactivation(
            vehicle,
            SagaStatus.ReleasingBlock,
            blocked: true,
            resumeStatus: SagaStatus.ReleasingBlock,
            errorCode: StateChangeFailureCodes.AccessDenied
        );
    }
}
