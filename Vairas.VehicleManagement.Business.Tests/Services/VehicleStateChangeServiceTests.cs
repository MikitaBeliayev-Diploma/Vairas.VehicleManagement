namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleStateChangeServiceTests : BusinessTestBase
{
    [Test]
    public async Task Missing_Scheduling_never_creates_a_fake_accepted_operation()
    {
        var vehicle = GivenVehicle();
        Scheduling.SetupGet(x => x.Enabled).Returns(false);

        var refused = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Change(vehicle, StateChangeType.Reactivate)
        );

        Assert.That(refused!.Message, Is.EqualTo(ErrorMessages.SchedulingNotConnected));
        VerifyCommitted(Times.Never());
        Assert.That(AddedStateChanges, Is.Empty);
        Assert.That(await Processor.ProcessAsync(new(School, Guid.NewGuid()), default), Is.False);
    }

    [Test]
    public void Invalid_transitions_and_stale_or_foreign_authority_are_rejected()
    {
        var vehicle = GivenVehicle();
        var id = vehicle.VehicleId;

        var invalid = Assert.ThrowsAsync<UnprocessableEntityException>(() =>
            Change(vehicle, StateChangeType.Deactivate)
        );
        Assert.That(invalid!.Message, Is.EqualTo(ErrorMessages.InvalidStateTransition));

        GivenSchoolReplies((_, response) => response with { SchoolId = Guid.NewGuid() });
        Assert.ThrowsAsync<ServiceUnavailableException>(() => Service.GetVehicleAsync(School, id, Actor, default));

        GivenSchoolReplies((_, response) => response);
        Assert.ThrowsAsync<UnauthorizedException>(() =>
            Service.GetVehicleAsync(School, id, new(Admin, Clock.GetUtcNow()), default)
        );
    }

    [Test]
    public async Task Request_stores_a_pending_operation_that_is_due_at_once()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active, revision: 3);
        Advance(TimeSpan.FromSeconds(5));

        var accepted = await Change(vehicle, StateChangeType.Deactivate);

        var operation = AddedStateChanges.Single();
        Assert.Multiple(() =>
        {
            Assert.That(operation.OperationId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(operation.SchoolId, Is.EqualTo(School));
            Assert.That(operation.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(operation.BranchId, Is.EqualTo(Branch));
            Assert.That(operation.ActorUserId, Is.EqualTo(Admin));
            Assert.That(operation.OperationType, Is.EqualTo(StateChangeType.Deactivate));
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Pending));
            Assert.That(operation.ResumeStatus, Is.EqualTo(SagaStatus.Pending));
            Assert.That(operation.ExpectedVehicleRevision, Is.EqualTo(3));
            Assert.That(operation.Reason, Is.EqualTo(TestData.Reason));
            Assert.That(operation.CorrelationId, Is.EqualTo(TestData.CorrelationId));
            Assert.That(operation.ReleaseOperationId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(operation.ReleaseOperationId, Is.Not.EqualTo(operation.OperationId));
            Assert.That(operation.BlockId, Is.Null);
            Assert.That(operation.BlockOperationId, Is.Null);
            Assert.That(operation.ErrorCode, Is.Null);
            Assert.That(operation.Attempts, Is.Zero);
            Assert.That(operation.LeaseToken, Is.Null);
            Assert.That(operation.CreatedAt, Is.EqualTo(DatabaseNow));
            Assert.That(operation.UpdatedAt, Is.EqualTo(DatabaseNow));
            Assert.That(operation.NextAttemptAt, Is.EqualTo(DatabaseNow));
            Assert.That(accepted, Is.EqualTo(operation.ToDto()));
            Assert.That(accepted.Status, Is.EqualTo(SagaStatus.Pending));
            // The vehicle itself changes only when the processor applies the operation.
            Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Active));
            Assert.That(vehicle.Revision, Is.EqualTo(3));
            Assert.That(Transactions, Is.EqualTo(new[] { (School, true) }));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Request_stores_an_idempotency_record_without_a_saved_response()
    {
        var vehicle = GivenVehicle();

        var accepted = await Change(vehicle, StateChangeType.Reactivate, "activate-key-01");

        var operation = AddedStateChanges.Single();
        var request = RecordedRequests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(request.RequestId, Is.EqualTo(accepted.OperationId));
            Assert.That(request.SchoolId, Is.EqualTo(School));
            Assert.That(request.ActorUserId, Is.EqualTo(Admin));
            Assert.That(request.CommandName, Is.EqualTo(CommandNames.StateChange));
            Assert.That(request.IdempotencyKey, Is.EqualTo("activate-key-01"));
            Assert.That(request.Fingerprint, Is.EqualTo(operation.Fingerprint));
            Assert.That(request.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(request.ResponseJson, Is.Null);
            Assert.That(request.CreatedAt, Is.EqualTo(DatabaseNow));
            // The journal entry is written by the processor when the vehicle really changes.
            Assert.That(RecordedOperations, Is.Empty);
        });
    }

    [Test]
    public async Task Request_trims_the_reason_before_it_is_stored_and_fingerprinted()
    {
        var vehicle = GivenVehicle();
        var command = TestData.StateChangeCommand(School, vehicle.VehicleId, StateChangeType.Reactivate, 1);

        await StateChangeService.RequestStateChangeAsync(
            command with
            {
                Reason = "  Planned test change ",
            },
            Actor,
            default
        );

        var operation = AddedStateChanges.Single();
        Assert.Multiple(() =>
        {
            Assert.That(operation.Reason, Is.EqualTo("Planned test change"));
            Assert.That(operation.Fingerprint, Is.EqualTo(CommandFingerprint.Compute(command)));
        });
    }

    [TestCase("key")]
    [TestCase("vehicle")]
    [TestCase("revision")]
    [TestCase("operation type")]
    [TestCase("blank reason")]
    [TestCase("long reason")]
    public void Request_rejects_an_invalid_argument_before_anyone_is_asked(string invalid)
    {
        var command = TestData.StateChangeCommand(School, GivenVehicle().VehicleId, StateChangeType.Reactivate, 1);
        command = invalid switch
        {
            "key" => command with { IdempotencyKey = "short" },
            "vehicle" => command with { VehicleId = Guid.Empty },
            "revision" => command with { ExpectedVehicleRevision = 0 },
            "operation type" => command with { OperationType = (StateChangeType)9 },
            "blank reason" => command with { Reason = "  " },
            "long reason" => command with
            {
                Reason = new string('r', StateChangeOperationMetadata.ReasonMaxLength + 1),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(invalid)),
        };

        Assert.ThrowsAsync<BadRequestException>(() =>
            StateChangeService.RequestStateChangeAsync(command, Actor, default)
        );

        VerifyNobodyWasAsked();
    }

    [Test]
    public void Request_with_a_blank_correlation_identifier_is_rejected_and_nothing_is_stored()
    {
        var vehicle = GivenVehicle();
        var command = TestData.StateChangeCommand(School, vehicle.VehicleId, StateChangeType.Reactivate, 1) with
        {
            CorrelationId = " ",
        };

        Assert.ThrowsAsync<BadRequestException>(() =>
            StateChangeService.RequestStateChangeAsync(command, Actor, default)
        );

        VerifyNothingWritten();
    }

    [Test]
    public void Request_is_denied_to_an_administrator_School_Management_does_not_confirm()
    {
        var vehicle = GivenVehicle();
        GivenSchoolReplies((_, reply) => reply with { Allowed = false });

        Assert.ThrowsAsync<ForbiddenException>(() => Change(vehicle, StateChangeType.Reactivate));

        Assert.That(Transactions, Is.Empty);
    }

    [Test]
    public void Request_for_an_unknown_vehicle_is_not_found()
    {
        var unknown = TestData.Vehicle(School, Branch);

        Assert.ThrowsAsync<NotFoundException>(() => Change(unknown, StateChangeType.Reactivate));

        VerifyNothingWritten();
    }

    [Test]
    public void Request_is_refused_while_another_state_change_of_the_vehicle_is_in_progress()
    {
        var vehicle = GivenVehicle();
        GivenStateChangeInProgress(vehicle);

        var conflict = Assert.ThrowsAsync<ConflictException>(() => Change(vehicle, StateChangeType.Reactivate));

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.StateChangeInProgress));
        VerifyNothingWritten();
    }

    [Test]
    public void Request_rejects_a_stale_vehicle_revision()
    {
        var vehicle = GivenVehicle(revision: 2);
        var command = TestData.StateChangeCommand(School, vehicle.VehicleId, StateChangeType.Reactivate, 1);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            StateChangeService.RequestStateChangeAsync(command, Actor, default)
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.RevisionConflict));
        VerifyNothingWritten();
    }

    [TestCase(StateChangeType.Deactivate, VehicleStatus.Inactive)]
    [TestCase(StateChangeType.Deactivate, VehicleStatus.UnderMaintenance)]
    [TestCase(StateChangeType.Reactivate, VehicleStatus.Active)]
    [TestCase(StateChangeType.Reactivate, VehicleStatus.UnderMaintenance)]
    public void Request_is_refused_when_the_status_of_the_vehicle_does_not_allow_the_change(
        StateChangeType type,
        VehicleStatus status
    )
    {
        var vehicle = GivenVehicle(status);

        var refused = Assert.ThrowsAsync<UnprocessableEntityException>(() => Change(vehicle, type));

        Assert.That(refused!.Message, Is.EqualTo(ErrorMessages.InvalidStateTransition));
        VerifyNothingWritten();
    }

    [Test]
    public void Request_is_not_stored_when_the_session_ends_before_it_is_accepted()
    {
        var vehicle = GivenVehicle();
        DatabaseNow = Start.AddMinutes(2);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() => Change(vehicle, StateChangeType.Reactivate));

        Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
        VerifyNothingWritten();
    }

    [Test]
    public async Task Reactivation_of_a_never_active_vehicle_has_no_block_to_give_back()
    {
        var vehicle = GivenVehicle();

        await Change(vehicle, StateChangeType.Reactivate);

        var operation = AddedStateChanges.Single();
        Assert.Multiple(() =>
        {
            Assert.That(operation.OperationType, Is.EqualTo(StateChangeType.Reactivate));
            Assert.That(operation.BlockId, Is.Null);
            Assert.That(operation.BlockOperationId, Is.Null);
        });
    }

    [Test]
    public async Task Reactivation_takes_over_the_block_of_the_last_deactivation()
    {
        var vehicle = GivenVehicle();
        var deactivation = GivenDeactivatedBefore(vehicle);

        var accepted = await Change(vehicle, StateChangeType.Reactivate);

        var operation = AddedStateChanges.Single();
        Assert.Multiple(() =>
        {
            Assert.That(operation.BlockId, Is.EqualTo(deactivation.BlockId));
            Assert.That(operation.BlockOperationId, Is.EqualTo(deactivation.OperationId));
            Assert.That(accepted.BlockId, Is.EqualTo(deactivation.BlockId));
        });
        // Whether the block is still active is asked later, when the processor applies the change.
        Scheduling.Verify(
            x => x.FindOutcomeAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Test]
    public void Reactivation_of_a_vehicle_this_service_did_not_create_is_refused()
    {
        var imported = TestData.Vehicle(School, Branch);
        GivenStored(imported);

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Change(imported, StateChangeType.Reactivate)
        );

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.VehicleOriginNotVerified));
        VerifyNothingWritten();
    }

    [Test]
    public void Reactivation_is_refused_when_the_last_completed_change_left_no_block()
    {
        var vehicle = GivenVehicle();
        GivenLastCompleted(
            vehicle,
            TestData.StateChange(vehicle, StateChangeType.Reactivate, SagaStatus.Completed, Admin, Start.AddDays(-1))
        );

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Change(vehicle, StateChangeType.Reactivate)
        );

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.BlockNotVerified));
        VerifyNothingWritten();
    }

    [Test]
    public async Task Deactivation_does_not_look_for_an_earlier_block()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);

        await Change(vehicle, StateChangeType.Deactivate);

        StateChanges.Verify(
            x => x.FindLastCompletedAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        Assert.That(AddedStateChanges.Single().BlockId, Is.Null);
    }

    [Test]
    public async Task Repeated_request_returns_the_operation_it_created_and_stores_nothing()
    {
        var vehicle = GivenVehicle();
        var first = await Change(vehicle, StateChangeType.Reactivate);
        var operation = AddedStateChanges.Single();
        GivenStored(operation);
        GivenRecorded(RecordedRequests.Single());
        // Everything that would refuse a new request: another change in progress and Scheduling not connected.
        GivenStateChangeInProgress(vehicle);
        Scheduling.SetupGet(x => x.Enabled).Returns(false);

        var command = TestData.StateChangeCommand(School, vehicle.VehicleId, StateChangeType.Reactivate, 1);
        var repeated = await StateChangeService.RequestStateChangeAsync(
            command with
            {
                CorrelationId = "other-correlation",
            },
            Actor,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(repeated.OperationId, Is.EqualTo(first.OperationId));
            Assert.That(AddedStateChanges, Has.Count.EqualTo(1));
            Assert.That(RecordedRequests, Has.Count.EqualTo(1));
            Assert.That(operation.CorrelationId, Is.EqualTo(TestData.CorrelationId));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Repeated_request_reports_how_far_the_operation_is_now()
    {
        var vehicle = GivenVehicle();
        var command = TestData.StateChangeCommand(School, vehicle.VehicleId, StateChangeType.Reactivate, 1);
        var stored = TestData.StateChange(vehicle, StateChangeType.Reactivate, SagaStatus.Completed, Admin, Start);
        GivenStored(stored);
        GivenRecorded(
            TestData.CommandRequest(
                School,
                Admin,
                CommandNames.StateChange,
                command.IdempotencyKey,
                CommandFingerprint.Compute(command),
                vehicle.VehicleId,
                responseJson: null,
                stored.OperationId
            )
        );

        var repeated = await StateChangeService.RequestStateChangeAsync(command, Actor, default);

        Assert.That(repeated, Is.EqualTo(stored.ToDto()));
        Assert.That(repeated.Status, Is.EqualTo(SagaStatus.Completed));
    }

    [Test]
    public async Task Key_reused_for_another_change_is_a_conflict()
    {
        var vehicle = GivenVehicle();
        await Change(vehicle, StateChangeType.Reactivate);
        GivenStored(AddedStateChanges.Single());
        GivenRecorded(RecordedRequests.Single());
        var other = TestData.StateChangeCommand(School, vehicle.VehicleId, StateChangeType.Reactivate, 1) with
        {
            Reason = "Another reason",
        };

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            StateChangeService.RequestStateChangeAsync(other, Actor, default)
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.IdempotencyKeyReused));
        Assert.That(AddedStateChanges, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Idempotency_record_without_its_operation_is_reported_as_unavailable()
    {
        var vehicle = GivenVehicle();
        await Change(vehicle, StateChangeType.Reactivate);
        GivenRecorded(RecordedRequests.Single());

        Assert.ThrowsAsync<ServiceUnavailableException>(() => Change(vehicle, StateChangeType.Reactivate));
    }

    [Test]
    public async Task Status_of_an_operation_is_read_in_a_reading_transaction()
    {
        var vehicle = GivenVehicle();
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Deactivate,
            SagaStatus.Rejected,
            Admin,
            Start,
            errorCode: "FUTURE_LESSONS_EXIST"
        );
        GivenStored(operation);

        var status = await StateChangeService.GetStateChangeAsync(
            School,
            vehicle.VehicleId,
            operation.OperationId,
            Actor,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(operation.ToDto()));
            Assert.That(status.ErrorCode, Is.EqualTo("FUTURE_LESSONS_EXIST"));
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false) }));
            Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, null, Admin) }));
        });
    }

    [Test]
    public void Status_rejects_empty_identifiers_before_anyone_is_asked()
    {
        Assert.ThrowsAsync<BadRequestException>(() =>
            StateChangeService.GetStateChangeAsync(School, Guid.Empty, Guid.NewGuid(), Actor, default)
        );
        Assert.ThrowsAsync<BadRequestException>(() =>
            StateChangeService.GetStateChangeAsync(School, Guid.NewGuid(), Guid.Empty, Actor, default)
        );

        VerifyNobodyWasAsked();
    }

    [Test]
    public void Status_of_an_operation_of_another_vehicle_is_not_found()
    {
        var vehicle = GivenVehicle();
        var operation = TestData.StateChange(vehicle, StateChangeType.Deactivate, SagaStatus.Pending, Admin, Start);
        GivenStored(operation);

        Assert.ThrowsAsync<NotFoundException>(() =>
            StateChangeService.GetStateChangeAsync(School, Guid.NewGuid(), operation.OperationId, Actor, default)
        );
    }

    [Test]
    public void Status_is_not_returned_when_the_session_ends_while_reading()
    {
        var vehicle = GivenVehicle();
        var operation = TestData.StateChange(vehicle, StateChangeType.Deactivate, SagaStatus.Pending, Admin, Start);
        GivenStored(operation);
        DatabaseNow = Start.AddMinutes(2);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() =>
            StateChangeService.GetStateChangeAsync(School, vehicle.VehicleId, operation.OperationId, Actor, default)
        );

        Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
    }

    private Task<StateChangeOperationDto> Change(Vehicle vehicle, StateChangeType type, string key = "state-key-01")
    {
        return StateChangeService.RequestStateChangeAsync(
            TestData.StateChangeCommand(School, vehicle.VehicleId, type, vehicle.Revision, key),
            Actor,
            default
        );
    }
}
