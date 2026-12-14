namespace Vairas.VehicleManagement.Business.Tests.Services;

/// <summary>The step of a deactivation that blocks the vehicle in Scheduling.</summary>
[TestFixture, Category("Unit")]
public sealed class StateChangeProcessorBlockTests : StateChangeProcessorTestBase
{
    [Test]
    public async Task Block_is_requested_when_Scheduling_has_no_outcome_of_the_command_yet()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Blocking);
        var blockId = Guid.NewGuid();
        GivenBlockIsAccepted(operation, blockId);

        var processed = await Process(operation);

        Assert.That(processed, Is.True);
        AssertMovedTo(operation, SagaStatus.SchedulingBlocked);
        Assert.Multiple(() =>
        {
            Assert.That(operation.BlockId, Is.EqualTo(blockId));
            Assert.That(operation.BlockOperationId, Is.EqualTo(operation.OperationId));
            Assert.That(operation.ErrorCode, Is.Null);
        });
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
        Scheduling.Verify(
            x => x.FindOutcomeAsync(School, operation.OperationId, It.IsAny<CancellationToken>()),
            Times.Once
        );
        Scheduling.Verify(
            x => x.BlockAsync(School, operation.OperationId, vehicle.VehicleId, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Test]
    public async Task Block_that_already_arrived_is_not_requested_a_second_time()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Blocking);
        var block = GivenBlock(operation.OperationId, vehicle.VehicleId, Guid.NewGuid());

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.SchedulingBlocked);
        Assert.That(operation.BlockId, Is.EqualTo(block.BlockId));
        Assert.That(operation.BlockOperationId, Is.EqualTo(operation.OperationId));
        Scheduling.Verify(
            x => x.BlockAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Test]
    public async Task Rejected_block_ends_the_deactivation_with_the_code_of_Scheduling()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Blocking);
        GivenBlockAnswer(
            new BlockResult(
                operation.OperationId,
                vehicle.VehicleId,
                BlockStatuses.Rejected,
                null,
                "FUTURE_LESSONS_EXIST"
            )
        );

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Rejected);
        Assert.Multiple(() =>
        {
            Assert.That(operation.ErrorCode, Is.EqualTo("FUTURE_LESSONS_EXIST"));
            Assert.That(operation.BlockId, Is.Null);
            Assert.That(operation.BlockOperationId, Is.Null);
        });
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
    }

    [Test]
    public async Task Rejected_block_without_a_code_is_recorded_as_a_scheduling_conflict()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Blocking);
        GivenBlockAnswer(new BlockResult(operation.OperationId, vehicle.VehicleId, BlockStatuses.Rejected, null, null));

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Rejected);
        Assert.That(operation.ErrorCode, Is.EqualTo(StateChangeFailureCodes.SchedulingConflict));
    }

    [TestCase("other operation")]
    [TestCase("other vehicle")]
    [TestCase("unknown status")]
    [TestCase("active without a block")]
    [TestCase("active with an empty block")]
    [TestCase("rejected with a block")]
    public async Task Block_outcome_that_does_not_fit_the_command_is_left_for_recovery(string wrong)
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Blocking);
        var valid = new BlockResult(
            operation.OperationId,
            vehicle.VehicleId,
            BlockStatuses.Active,
            Guid.NewGuid(),
            null
        );
        GivenBlockAnswer(
            wrong switch
            {
                "other operation" => valid with { OperationId = Guid.NewGuid() },
                "other vehicle" => valid with { VehicleId = Guid.NewGuid() },
                "unknown status" => valid with { Status = BlockStatuses.Released },
                "active without a block" => valid with { BlockId = null },
                "active with an empty block" => valid with { BlockId = Guid.Empty },
                _ => valid with { Status = BlockStatuses.Rejected },
            }
        );

        var processed = await Process(operation);

        Assert.That(processed, Is.True);
        AssertLeftForRecovery(operation, SagaStatus.Blocking, StateChangeFailureCodes.DependencyUnavailable);
        Assert.Multiple(() =>
        {
            Assert.That(operation.BlockId, Is.Null);
            Assert.That(operation.BlockOperationId, Is.Null);
        });
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
    }

    [Test]
    public async Task Stored_outcome_that_does_not_fit_the_command_is_not_replaced_by_a_new_block()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Blocking);
        GivenBlock(operation.OperationId, vehicle.VehicleId, Guid.NewGuid(), BlockStatuses.Released);

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.Blocking, StateChangeFailureCodes.DependencyUnavailable);
        Scheduling.Verify(
            x => x.BlockAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Test]
    public async Task Unreachable_Scheduling_leaves_the_block_step_for_recovery()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Blocking);
        Scheduling
            .Setup(x => x.FindOutcomeAsync(School, operation.OperationId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceUnavailableException());

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.Blocking, StateChangeFailureCodes.DependencyUnavailable);
        Scheduling.Verify(
            x => x.BlockAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Test]
    public async Task Block_whose_answer_was_lost_is_found_by_the_next_attempt()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Blocking);
        var blockId = Guid.NewGuid();
        // Scheduling stores the block, but the answer never arrives.
        Scheduling
            .Setup(x => x.BlockAsync(School, operation.OperationId, vehicle.VehicleId, It.IsAny<CancellationToken>()))
            .Callback(() => GivenBlock(operation.OperationId, vehicle.VehicleId, blockId))
            .ThrowsAsync(new ServiceUnavailableException());

        await Process(operation);
        AssertLeftForRecovery(operation, SagaStatus.Blocking, StateChangeFailureCodes.DependencyUnavailable);
        Advance(TimeSpan.FromSeconds(310));
        await Process(operation);

        AssertMovedTo(operation, SagaStatus.SchedulingBlocked);
        Assert.Multiple(() =>
        {
            Assert.That(operation.BlockId, Is.EqualTo(blockId));
            Assert.That(operation.ErrorCode, Is.Null);
            Assert.That(operation.Attempts, Is.EqualTo(2));
        });
        Scheduling.Verify(
            x => x.BlockAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Test]
    public async Task Block_is_not_stored_when_the_lease_was_lost_while_Scheduling_was_asked()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.Blocking);
        GivenBlockIsAccepted(operation, Guid.NewGuid());
        GivenLeaseLostAfterTheClaim(operation);

        await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Blocking));
            Assert.That(operation.BlockId, Is.Null);
            Assert.That(operation.BlockOperationId, Is.Null);
        });
        VerifyCommitted(Times.Once());
    }

    private void GivenBlockIsAccepted(StateChangeOperation operation, Guid blockId)
    {
        GivenBlockAnswer(
            new BlockResult(operation.OperationId, operation.VehicleId, BlockStatuses.Active, blockId, null)
        );
    }

    /// <summary>Scheduling has no outcome of the block command yet and answers the command with the given result.</summary>
    private void GivenBlockAnswer(BlockResult answer)
    {
        Scheduling
            .Setup(x =>
                x.BlockAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(answer);
    }
}
