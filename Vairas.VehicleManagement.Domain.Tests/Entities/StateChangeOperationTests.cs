namespace Vairas.VehicleManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class StateChangeOperationTests
{
    private const string Refused = "ACCESS_DENIED";

    private static readonly DateTimeOffset Now = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    private static StateChangeOperation NewOperation(
        StateChangeType type,
        SagaStatus status = SagaStatus.Pending,
        Guid? blockId = null
    )
    {
        return new()
        {
            OperationId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            VehicleId = Guid.NewGuid(),
            ActorUserId = Guid.NewGuid(),
            BranchId = Guid.NewGuid(),
            ReleaseOperationId = Guid.NewGuid(),
            OperationType = type,
            Status = status,
            ResumeStatus = SagaStatus.Pending,
            BlockId = blockId,
            BlockOperationId = blockId.HasValue ? Guid.NewGuid() : null,
            ExpectedVehicleRevision = 1,
            Reason = "Planned change",
            CreatedAt = Now,
            UpdatedAt = Now,
            NextAttemptAt = Now,
        };
    }

    private static StateChangeOperation Leased(StateChangeOperation operation)
    {
        operation.Lease(Guid.NewGuid(), Now.AddMinutes(2), Now);
        return operation;
    }

    [TestCase(SagaStatus.Completed, true)]
    [TestCase(SagaStatus.Rejected, true)]
    [TestCase(SagaStatus.Pending, false)]
    [TestCase(SagaStatus.Blocking, false)]
    [TestCase(SagaStatus.SchedulingBlocked, false)]
    [TestCase(SagaStatus.ApplyingVehicleState, false)]
    [TestCase(SagaStatus.ReleasingBlock, false)]
    [TestCase(SagaStatus.NeedsRecovery, false)]
    public void Only_a_completed_or_rejected_operation_is_finished(SagaStatus status, bool finished)
    {
        Assert.That(NewOperation(StateChangeType.Deactivate, status).IsFinished, Is.EqualTo(finished));
    }

    [Test]
    public void Operation_in_recovery_continues_at_the_step_that_failed()
    {
        var operation = Leased(NewOperation(StateChangeType.Deactivate, SagaStatus.Blocking));
        operation.ScheduleRetry(SagaStatus.Blocking, "DEPENDENCY_UNAVAILABLE", Now.AddSeconds(4), Now);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.NeedsRecovery));
            Assert.That(operation.CurrentStep, Is.EqualTo(SagaStatus.Blocking));
        });
    }

    [Test]
    public void Operation_outside_recovery_is_at_the_step_of_its_status()
    {
        Assert.That(
            NewOperation(StateChangeType.Reactivate, SagaStatus.ApplyingVehicleState).CurrentStep,
            Is.EqualTo(SagaStatus.ApplyingVehicleState)
        );
    }

    [Test]
    public void Only_a_deactivation_that_releases_its_block_is_compensating()
    {
        Assert.Multiple(() =>
        {
            Assert.That(NewOperation(StateChangeType.Deactivate, SagaStatus.ReleasingBlock).IsCompensating, Is.True);
            Assert.That(NewOperation(StateChangeType.Reactivate, SagaStatus.ReleasingBlock).IsCompensating, Is.False);
            Assert.That(NewOperation(StateChangeType.Deactivate, SagaStatus.Blocking).IsCompensating, Is.False);
        });
    }

    [Test]
    public void Due_operation_that_nobody_holds_can_be_claimed()
    {
        Assert.That(NewOperation(StateChangeType.Deactivate).CanBeClaimed(Now), Is.True);
    }

    [Test]
    public void Finished_operation_cannot_be_claimed()
    {
        Assert.That(NewOperation(StateChangeType.Deactivate, SagaStatus.Completed).CanBeClaimed(Now), Is.False);
    }

    [Test]
    public void Operation_that_is_not_due_yet_cannot_be_claimed()
    {
        var operation = NewOperation(StateChangeType.Deactivate);
        operation.NextAttemptAt = Now.AddSeconds(1);

        Assert.That(operation.CanBeClaimed(Now), Is.False);
    }

    [Test]
    public void Leased_operation_cannot_be_claimed_until_the_lease_runs_out()
    {
        var operation = Leased(NewOperation(StateChangeType.Deactivate));

        Assert.Multiple(() =>
        {
            Assert.That(operation.CanBeClaimed(Now.AddMinutes(2).AddTicks(-1)), Is.False);
            Assert.That(operation.CanBeClaimed(Now.AddMinutes(2)), Is.True);
        });
    }

    [Test]
    public void Lease_counts_the_attempt_and_belongs_to_its_worker_until_it_runs_out()
    {
        var operation = NewOperation(StateChangeType.Deactivate);
        var lease = Guid.NewGuid();

        operation.Lease(lease, Now.AddMinutes(2), Now.AddSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(operation.Attempts, Is.EqualTo(1));
            Assert.That(operation.UpdatedAt, Is.EqualTo(Now.AddSeconds(1)));
            Assert.That(operation.IsLeasedBy(lease, Now), Is.True);
            Assert.That(operation.IsLeasedBy(Guid.NewGuid(), Now), Is.False);
            Assert.That(operation.IsLeasedBy(lease, Now.AddMinutes(2)), Is.False);
        });
    }

    [Test]
    public void Moving_to_a_step_gives_the_operation_back_due_at_once_and_drops_an_earlier_error()
    {
        var operation = Leased(NewOperation(StateChangeType.Deactivate, SagaStatus.NeedsRecovery));
        operation.ErrorCode = "DEPENDENCY_UNAVAILABLE";
        var movedAt = Now.AddSeconds(5);

        operation.MoveTo(SagaStatus.SchedulingBlocked, movedAt);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.SchedulingBlocked));
            Assert.That(operation.ErrorCode, Is.Null);
            Assert.That(operation.NextAttemptAt, Is.EqualTo(movedAt));
            Assert.That(operation.UpdatedAt, Is.EqualTo(movedAt));
            Assert.That(operation.LeaseToken, Is.Null);
            Assert.That(operation.LeaseUntil, Is.Null);
        });
    }

    [Test]
    public void Attached_block_is_remembered_with_the_operation_that_acquired_it()
    {
        var operation = NewOperation(StateChangeType.Reactivate);
        var (block, owner) = (Guid.NewGuid(), Guid.NewGuid());

        operation.AttachBlock(block, owner);

        Assert.Multiple(() =>
        {
            Assert.That(operation.BlockId, Is.EqualTo(block));
            Assert.That(operation.BlockOperationId, Is.EqualTo(owner));
        });
    }

    [Test]
    public void Applied_deactivation_is_completed_and_keeps_its_block()
    {
        var operation = Leased(
            NewOperation(StateChangeType.Deactivate, SagaStatus.ApplyingVehicleState, Guid.NewGuid())
        );

        operation.CompleteVehicleChange(VehicleStatus.Inactive, Now);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Completed));
            Assert.That(operation.ResultVehicleStatus, Is.EqualTo(VehicleStatus.Inactive));
            Assert.That(operation.BlockId, Is.Not.Null);
            Assert.That(operation.LeaseToken, Is.Null);
        });
    }

    [Test]
    public void Applied_reactivation_with_a_block_goes_on_to_release_it()
    {
        var operation = Leased(
            NewOperation(StateChangeType.Reactivate, SagaStatus.ApplyingVehicleState, Guid.NewGuid())
        );
        operation.ErrorCode = "DEPENDENCY_UNAVAILABLE";

        operation.CompleteVehicleChange(VehicleStatus.Active, Now);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.ReleasingBlock));
            Assert.That(operation.ResultVehicleStatus, Is.EqualTo(VehicleStatus.Active));
            Assert.That(operation.ErrorCode, Is.Null);
            Assert.That(operation.NextAttemptAt, Is.EqualTo(Now));
        });
    }

    [Test]
    public void Applied_reactivation_of_a_never_active_vehicle_is_completed_at_once()
    {
        var operation = Leased(NewOperation(StateChangeType.Reactivate, SagaStatus.ApplyingVehicleState));

        operation.CompleteVehicleChange(VehicleStatus.Active, Now);

        Assert.That(operation.Status, Is.EqualTo(SagaStatus.Completed));
    }

    [Test]
    public void Rejection_ends_the_operation_and_keeps_the_reason()
    {
        var operation = Leased(NewOperation(StateChangeType.Deactivate, SagaStatus.Blocking));

        operation.Reject("SCHEDULING_CONFLICT", Now.AddSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Rejected));
            Assert.That(operation.IsFinished, Is.True);
            Assert.That(operation.ErrorCode, Is.EqualTo("SCHEDULING_CONFLICT"));
            Assert.That(operation.ResumeStatus, Is.EqualTo(SagaStatus.Pending));
            Assert.That(operation.LeaseToken, Is.Null);
            Assert.That(operation.NextAttemptAt, Is.EqualTo(Now.AddSeconds(1)));
        });
    }

    [Test]
    public void Rejection_of_a_failed_step_records_the_step_and_the_reason()
    {
        var operation = Leased(NewOperation(StateChangeType.Reactivate, SagaStatus.ApplyingVehicleState));

        operation.RejectFailedStep(SagaStatus.ApplyingVehicleState, Refused, Now);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Rejected));
            Assert.That(operation.ResumeStatus, Is.EqualTo(SagaStatus.ApplyingVehicleState));
            Assert.That(operation.ErrorCode, Is.EqualTo(Refused));
        });
    }

    [Test]
    public void Compensation_starts_the_release_of_the_block_and_keeps_the_reason()
    {
        var operation = Leased(
            NewOperation(StateChangeType.Deactivate, SagaStatus.ApplyingVehicleState, Guid.NewGuid())
        );

        operation.StartCompensation(Refused, Now.AddSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.ReleasingBlock));
            Assert.That(operation.ResumeStatus, Is.EqualTo(SagaStatus.ReleasingBlock));
            Assert.That(operation.IsCompensating, Is.True);
            Assert.That(operation.ErrorCode, Is.EqualTo(Refused));
            Assert.That(operation.NextAttemptAt, Is.EqualTo(Now.AddSeconds(1)));
            Assert.That(operation.LeaseToken, Is.Null);
        });
    }

    [Test]
    public void Finished_compensation_ends_rejected_with_the_original_reason()
    {
        var operation = Leased(
            NewOperation(StateChangeType.Deactivate, SagaStatus.ApplyingVehicleState, Guid.NewGuid())
        );
        operation.StartCompensation(Refused, Now);

        operation.MoveTo(SagaStatus.Rejected, Now.AddSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Rejected));
            Assert.That(operation.ErrorCode, Is.EqualTo(Refused));
        });
    }

    [Test]
    public void Retry_leaves_the_failed_step_for_later_with_the_reason()
    {
        var operation = Leased(NewOperation(StateChangeType.Deactivate, SagaStatus.Blocking));
        var retryAt = Now.AddSeconds(8);

        operation.ScheduleRetry(SagaStatus.Blocking, "DEPENDENCY_UNAVAILABLE", retryAt, Now.AddSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.NeedsRecovery));
            Assert.That(operation.ResumeStatus, Is.EqualTo(SagaStatus.Blocking));
            Assert.That(operation.ErrorCode, Is.EqualTo("DEPENDENCY_UNAVAILABLE"));
            Assert.That(operation.NextAttemptAt, Is.EqualTo(retryAt));
            Assert.That(operation.UpdatedAt, Is.EqualTo(Now.AddSeconds(1)));
            Assert.That(operation.LeaseToken, Is.Null);
            Assert.That(operation.CanBeClaimed(retryAt.AddTicks(-1)), Is.False);
            Assert.That(operation.CanBeClaimed(retryAt), Is.True);
        });
    }

    [Test]
    public void Failed_compensation_is_retried_and_keeps_the_reason_the_deactivation_was_refused_for()
    {
        var operation = Leased(
            NewOperation(StateChangeType.Deactivate, SagaStatus.ApplyingVehicleState, Guid.NewGuid())
        );
        operation.StartCompensation(Refused, Now);

        operation.ScheduleRetry(SagaStatus.ReleasingBlock, "DEPENDENCY_UNAVAILABLE", Now.AddSeconds(4), Now);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.NeedsRecovery));
            Assert.That(operation.CurrentStep, Is.EqualTo(SagaStatus.ReleasingBlock));
            Assert.That(operation.ErrorCode, Is.EqualTo(Refused));
        });
    }

    [Test]
    public void Failed_release_of_a_reactivation_records_the_new_reason()
    {
        var operation = Leased(NewOperation(StateChangeType.Reactivate, SagaStatus.ReleasingBlock, Guid.NewGuid()));

        operation.ScheduleRetry(SagaStatus.ReleasingBlock, "DEPENDENCY_UNAVAILABLE", Now.AddSeconds(4), Now);

        Assert.That(operation.ErrorCode, Is.EqualTo("DEPENDENCY_UNAVAILABLE"));
    }
}
