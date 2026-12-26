namespace Vairas.VehicleManagement.Business.Tests.Services;

/// <summary>The step that changes the status of the vehicle, and what happens when it cannot.</summary>
[TestFixture, Category("Unit")]
public sealed class StateChangeProcessorApplyTests : StateChangeProcessorTestBase
{
    [Test]
    public async Task Reactivation_of_a_never_active_vehicle_completes_without_asking_Scheduling()
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);
        Advance(TimeSpan.FromSeconds(5));

        var processed = await Process(operation);

        Assert.That(processed, Is.True);
        AssertMovedTo(operation, SagaStatus.Completed);
        Assert.Multiple(() =>
        {
            Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Active));
            Assert.That(vehicle.Revision, Is.EqualTo(2));
            Assert.That(vehicle.UpdatedAt, Is.EqualTo(DatabaseNow));
            Assert.That(operation.ResultVehicleStatus, Is.EqualTo(VehicleStatus.Active));
            Assert.That(operation.ErrorCode, Is.Null);
            Assert.That(OutboxMessages.Single().EventType, Is.EqualTo(VehicleEventTypes.VehicleActivated));
        });
        Scheduling.Verify(
            x => x.FindOutcomeAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        VerifyNeverReleased();
        // The claim and the change of the vehicle.
        VerifyCommitted(Times.Exactly(2));
    }

    [Test]
    public async Task Reactivation_of_a_blocked_vehicle_becomes_active_first_and_then_releases_the_block()
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState, blocked: true);
        GivenActiveBlock(operation);

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.ReleasingBlock);
        Assert.Multiple(() =>
        {
            Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Active));
            Assert.That(operation.ResultVehicleStatus, Is.EqualTo(VehicleStatus.Active));
            Assert.That(OutboxMessages, Has.Count.EqualTo(1));
        });
        Scheduling.Verify(
            x => x.FindOutcomeAsync(School, operation.BlockOperationId!.Value, It.IsAny<CancellationToken>()),
            Times.Once
        );
        VerifyNeverReleased();
    }

    [Test]
    public async Task Deactivation_is_applied_under_its_own_active_block_and_completes()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active, revision: 2);
        var operation = GivenDeactivation(vehicle, SagaStatus.ApplyingVehicleState, blocked: true);
        GivenActiveBlock(operation);
        var blockId = operation.BlockId;

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Completed);
        Assert.Multiple(() =>
        {
            Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Inactive));
            Assert.That(vehicle.Revision, Is.EqualTo(3));
            Assert.That(operation.ResultVehicleStatus, Is.EqualTo(VehicleStatus.Inactive));
            // The block stays: it is what keeps the inactive vehicle from being booked.
            Assert.That(operation.BlockId, Is.EqualTo(blockId));
            Assert.That(OutboxMessages.Single().EventType, Is.EqualTo(VehicleEventTypes.VehicleDeactivated));
        });
        VerifyNeverReleased();
    }

    [Test]
    public async Task Applied_change_is_written_to_the_journal()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active, revision: 2);
        var operation = GivenDeactivation(vehicle, SagaStatus.ApplyingVehicleState, blocked: true);
        GivenActiveBlock(operation);

        await Process(operation);

        var entry = RecordedOperations.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entry.OperationId, Is.EqualTo(operation.OperationId));
            Assert.That(entry.SchoolId, Is.EqualTo(School));
            Assert.That(entry.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(entry.ActorUserId, Is.EqualTo(Admin));
            Assert.That(entry.Channel, Is.EqualTo(Channel.Web));
            Assert.That(entry.CommandName, Is.EqualTo("Deactivate"));
            Assert.That(entry.RequestFingerprint, Is.EqualTo(operation.Fingerprint));
            Assert.That(entry.ExpectedVehicleRevision, Is.EqualTo(2));
            Assert.That(entry.ResultingVehicleRevision, Is.EqualTo(3));
            Assert.That(entry.Reason, Is.EqualTo(TestData.Reason));
            Assert.That(entry.RecordedAt, Is.EqualTo(DatabaseNow));
        });
    }

    [Test]
    public async Task Applied_change_is_announced_with_the_new_revision_of_the_vehicle()
    {
        var vehicle = GivenVehicle(revision: 4);
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);

        await Process(operation);

        var message = OutboxMessages.Single();
        Assert.Multiple(() =>
        {
            Assert.That(message.SchoolId, Is.EqualTo(School));
            Assert.That(message.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(message.AggregateVersion, Is.EqualTo(5));
            Assert.That(message.CorrelationId, Is.EqualTo(TestData.CorrelationId));
            Assert.That(message.OccurredAt, Is.EqualTo(DatabaseNow));
            Assert.That(message.NextAttemptAt, Is.EqualTo(DatabaseNow));
            Assert.That(message.PublishedAt, Is.Null);
        });
    }

    [Test]
    public async Task Administrator_is_confirmed_again_for_the_branch_of_the_vehicle_before_the_change()
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);

        await Process(operation);

        Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, Branch, Admin) }));
        Users.Verify(x => x.RequireActiveAsync(Admin, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Deactivation_without_a_recorded_block_is_left_for_recovery()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.ApplyingVehicleState);

        await Process(operation);

        AssertLeftForRecovery(
            operation,
            SagaStatus.ApplyingVehicleState,
            StateChangeFailureCodes.DependencyUnavailable
        );
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
    }

    [TestCase("unknown to Scheduling")]
    [TestCase("released")]
    [TestCase("other block")]
    [TestCase("other vehicle")]
    [TestCase("other operation")]
    public async Task Vehicle_is_not_changed_when_the_block_cannot_be_verified(string wrong)
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.ApplyingVehicleState, blocked: true);
        var valid = new BlockResult(
            operation.OperationId,
            vehicle.VehicleId,
            BlockStatuses.Active,
            operation.BlockId,
            null
        );
        BlockResult? outcome = wrong switch
        {
            "unknown to Scheduling" => null,
            "released" => valid with { Status = BlockStatuses.Released },
            "other block" => valid with { BlockId = Guid.NewGuid() },
            "other vehicle" => valid with { VehicleId = Guid.NewGuid() },
            _ => valid with { OperationId = Guid.NewGuid() },
        };
        Scheduling
            .Setup(x => x.FindOutcomeAsync(School, operation.OperationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(outcome);

        await Process(operation);

        AssertLeftForRecovery(
            operation,
            SagaStatus.ApplyingVehicleState,
            StateChangeFailureCodes.DependencyUnavailable
        );
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
    }

    [Test]
    public async Task Reactivation_is_not_applied_when_the_block_of_the_inactive_vehicle_cannot_be_verified()
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState, blocked: true);
        GivenBlock(operation.BlockOperationId!.Value, vehicle.VehicleId, operation.BlockId, BlockStatuses.Released);

        await Process(operation);

        AssertLeftForRecovery(
            operation,
            SagaStatus.ApplyingVehicleState,
            StateChangeFailureCodes.DependencyUnavailable
        );
        AssertVehicleUntouched(vehicle, VehicleStatus.Inactive);
    }

    [Test]
    public async Task Vehicle_is_not_changed_when_the_lease_was_lost_before_the_change()
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);
        GivenLeaseLostAfterTheClaim(operation);

        var processed = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(processed, Is.True);
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.ApplyingVehicleState));
            Assert.That(operation.ResultVehicleStatus, Is.Null);
        });
        AssertVehicleUntouched(vehicle, VehicleStatus.Inactive);
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Confirmation_that_ran_out_before_the_change_is_left_for_recovery()
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);
        // School Management confirms for thirty seconds; the transaction starts a minute later.
        GivenSchoolReplies(
            (_, reply) =>
            {
                DatabaseNow = DatabaseNow.AddMinutes(1);
                return reply;
            }
        );

        await Process(operation);

        AssertLeftForRecovery(
            operation,
            SagaStatus.ApplyingVehicleState,
            StateChangeFailureCodes.DependencyUnavailable
        );
        AssertVehicleUntouched(vehicle, VehicleStatus.Inactive);
    }

    [Test]
    public async Task Vehicle_that_changed_since_the_request_is_left_for_recovery_as_a_conflict()
    {
        var vehicle = GivenVehicle(revision: 2);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Reactivate,
            SagaStatus.ApplyingVehicleState,
            Admin,
            DatabaseNow,
            expectedRevision: 1
        );
        GivenStored(operation);

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.ApplyingVehicleState, StateChangeFailureCodes.ResourceConflict);
        AssertVehicleUntouched(vehicle, VehicleStatus.Inactive, revision: 2);
    }

    [Test]
    public async Task Vehicle_that_no_longer_exists_is_left_for_recovery_as_not_found()
    {
        var gone = TestData.Vehicle(School, Branch);
        var operation = GivenReactivation(gone, SagaStatus.ApplyingVehicleState);

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.ApplyingVehicleState, StateChangeFailureCodes.NotFound);
    }

    [Test]
    public async Task Vehicle_without_any_category_is_left_for_recovery_as_not_valid()
    {
        var vehicle = TestData.Vehicle(School, Branch);
        GivenStored(vehicle);
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.ApplyingVehicleState, StateChangeFailureCodes.ValidationFailed);
        AssertVehicleUntouched(vehicle, VehicleStatus.Inactive);
    }

    [Test]
    public async Task Unreachable_School_Management_is_left_for_recovery()
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);
        Schools
            .Setup(x => x.ValidateAsync(It.IsAny<VehicleAuthorityRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceUnavailableException());

        await Process(operation);

        AssertLeftForRecovery(
            operation,
            SagaStatus.ApplyingVehicleState,
            StateChangeFailureCodes.DependencyUnavailable
        );
        AssertVehicleUntouched(vehicle, VehicleStatus.Inactive);
    }

    [TestCase("inactive user")]
    [TestCase("school refuses")]
    public async Task Reactivation_by_an_administrator_who_lost_the_right_is_rejected_and_keeps_the_block(string cause)
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState, blocked: true);
        GivenActiveBlock(operation);
        GivenAdministratorLostTheRight(cause);

        var processed = await Process(operation);

        Assert.That(processed, Is.True);
        AssertMovedTo(operation, SagaStatus.Rejected);
        Assert.Multiple(() =>
        {
            Assert.That(operation.ErrorCode, Is.EqualTo(StateChangeFailureCodes.AccessDenied));
            Assert.That(operation.ResumeStatus, Is.EqualTo(SagaStatus.ApplyingVehicleState));
            Assert.That(operation.ResultVehicleStatus, Is.Null);
        });
        AssertVehicleUntouched(vehicle, VehicleStatus.Inactive);
        VerifyNeverReleased();
    }

    [TestCase("inactive user")]
    [TestCase("school refuses")]
    public async Task Deactivation_by_an_administrator_who_lost_the_right_goes_on_to_give_its_block_back(string cause)
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.ApplyingVehicleState, blocked: true);
        GivenActiveBlock(operation);
        GivenAdministratorLostTheRight(cause);

        await Process(operation);

        // The block is given back by the next step, which is due at once and keeps the reason of the refusal.
        AssertMovedTo(operation, SagaStatus.ReleasingBlock);
        Assert.Multiple(() =>
        {
            Assert.That(operation.ResumeStatus, Is.EqualTo(SagaStatus.ReleasingBlock));
            Assert.That(operation.ErrorCode, Is.EqualTo(StateChangeFailureCodes.AccessDenied));
            Assert.That(operation.BlockId, Is.Not.Null);
        });
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
        VerifyNeverReleased();
    }

    [Test]
    public async Task Refused_deactivation_that_holds_no_block_is_rejected_at_once()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenDeactivation(vehicle, SagaStatus.ApplyingVehicleState);
        GivenInactiveUser(Admin);

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Rejected);
        Assert.That(operation.ErrorCode, Is.EqualTo(StateChangeFailureCodes.AccessDenied));
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
    }

    [Test]
    public async Task Reactivation_of_a_vehicle_that_is_not_inactive_is_rejected_as_a_broken_rule()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Rejected);
        Assert.That(operation.ErrorCode, Is.EqualTo(StateChangeFailureCodes.BusinessRuleRejected));
        AssertVehicleUntouched(vehicle, VehicleStatus.Active);
    }

    [Test]
    public async Task Deactivation_of_a_vehicle_that_is_not_active_goes_on_to_give_its_block_back()
    {
        var vehicle = GivenVehicle(VehicleStatus.UnderMaintenance);
        var operation = GivenDeactivation(vehicle, SagaStatus.ApplyingVehicleState, blocked: true);
        GivenActiveBlock(operation);

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.ReleasingBlock);
        Assert.That(operation.ErrorCode, Is.EqualTo(StateChangeFailureCodes.BusinessRuleRejected));
        AssertVehicleUntouched(vehicle, VehicleStatus.UnderMaintenance);
    }

    [Test]
    public async Task Vehicle_with_a_category_that_left_the_catalogue_cannot_be_reactivated()
    {
        var vehicle = GivenVehicle();
        GivenCategories(vehicle, "C");
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);

        await Process(operation);

        AssertMovedTo(operation, SagaStatus.Rejected);
        Assert.That(operation.ErrorCode, Is.EqualTo(StateChangeFailureCodes.BusinessRuleRejected));
        AssertVehicleUntouched(vehicle, VehicleStatus.Inactive);
    }

    private void GivenAdministratorLostTheRight(string cause)
    {
        if (cause == "inactive user")
        {
            GivenInactiveUser(Admin);
        }
        else
        {
            GivenSchoolReplies((_, reply) => reply with { Allowed = false });
        }
    }
}
