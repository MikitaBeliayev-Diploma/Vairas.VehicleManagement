namespace Vairas.VehicleManagement.Business.Tests.Services;

/// <summary>
/// One call of the processor carries out one step of a stored state change. The repository mock returns the same
/// operation in every transaction of the call, so a test sees what the step stored by looking at the operation.
/// </summary>
public abstract class StateChangeProcessorTestBase : BusinessTestBase
{
    /// <summary>A stored deactivation. With a block it owns the block it acquired in Scheduling.</summary>
    protected StateChangeOperation GivenDeactivation(
        Vehicle vehicle,
        SagaStatus status,
        bool blocked = false,
        SagaStatus resumeStatus = SagaStatus.Pending,
        string? errorCode = null,
        int attempts = 0
    )
    {
        var operationId = Guid.NewGuid();
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Deactivate,
            status,
            Admin,
            DatabaseNow,
            operationId,
            blockId: blocked ? Guid.NewGuid() : null,
            blockOperationId: blocked ? operationId : null,
            resumeStatus,
            errorCode,
            attempts
        );
        GivenStored(operation);
        return operation;
    }

    /// <summary>A stored reactivation. With a block it gives back the block of the deactivation before it.</summary>
    protected StateChangeOperation GivenReactivation(
        Vehicle vehicle,
        SagaStatus status,
        bool blocked = false,
        SagaStatus resumeStatus = SagaStatus.Pending,
        string? errorCode = null
    )
    {
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Reactivate,
            status,
            Admin,
            DatabaseNow,
            blockId: blocked ? Guid.NewGuid() : null,
            blockOperationId: blocked ? Guid.NewGuid() : null,
            resumeStatus: resumeStatus,
            errorCode: errorCode
        );
        GivenStored(operation);
        return operation;
    }

    /// <summary>Scheduling still holds the block the operation relies on.</summary>
    protected void GivenActiveBlock(StateChangeOperation operation)
    {
        GivenBlock(operation.BlockOperationId!.Value, operation.VehicleId, operation.BlockId);
    }

    /// <summary>Scheduling answers the release of the block of the operation with the given result.</summary>
    protected void GivenRelease(StateChangeOperation operation, BlockResult result)
    {
        Scheduling
            .Setup(x =>
                x.ReleaseAsync(
                    School,
                    operation.BlockId!.Value,
                    operation.BlockOperationId!.Value,
                    operation.ReleaseOperationId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(result);
    }

    /// <summary>What Scheduling answers when it released the block of the operation.</summary>
    protected static BlockResult Released(StateChangeOperation operation)
    {
        return new(operation.ReleaseOperationId, operation.VehicleId, BlockStatuses.Released, operation.BlockId, null);
    }

    protected Task<bool> Process(StateChangeOperation operation)
    {
        return Processor.ProcessAsync(new WorkItem(operation.SchoolId, operation.OperationId), default);
    }

    /// <summary>The worker lost the operation right after it claimed it: another worker took it over.</summary>
    protected void GivenLeaseLostAfterTheClaim(StateChangeOperation operation)
    {
        AfterCommit(1, () => TestData.Lease(operation, DatabaseNow.AddMinutes(2)));
    }

    protected void VerifyNeverReleased()
    {
        Scheduling.Verify(
            x =>
                x.ReleaseAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    /// <summary>The step stored its result and gave the operation back to the queue, due at once.</summary>
    protected void AssertMovedTo(StateChangeOperation operation, SagaStatus status)
    {
        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(status));
            Assert.That(operation.LeaseToken, Is.Null);
            Assert.That(operation.LeaseUntil, Is.Null);
            Assert.That(operation.NextAttemptAt, Is.EqualTo(DatabaseNow));
            Assert.That(operation.UpdatedAt, Is.EqualTo(DatabaseNow));
        });
    }

    /// <summary>The step failed in a way a later attempt may overcome: it is repeated from the same step.</summary>
    protected void AssertLeftForRecovery(StateChangeOperation operation, SagaStatus step, string errorCode)
    {
        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.NeedsRecovery));
            Assert.That(operation.ResumeStatus, Is.EqualTo(step));
            Assert.That(operation.ErrorCode, Is.EqualTo(errorCode));
            Assert.That(operation.LeaseToken, Is.Null);
            Assert.That(operation.LeaseUntil, Is.Null);
            Assert.That(operation.NextAttemptAt, Is.GreaterThan(DatabaseNow));
            Assert.That(operation.UpdatedAt, Is.EqualTo(DatabaseNow));
        });
    }

    /// <summary>The step neither changed the vehicle nor wrote the journal entry and the event.</summary>
    protected void AssertVehicleUntouched(Vehicle vehicle, VehicleStatus status, long revision = 1)
    {
        Assert.Multiple(() =>
        {
            Assert.That(vehicle.Status, Is.EqualTo(status));
            Assert.That(vehicle.Revision, Is.EqualTo(revision));
            Assert.That(RecordedOperations, Is.Empty);
            Assert.That(OutboxMessages, Is.Empty);
        });
    }
}
