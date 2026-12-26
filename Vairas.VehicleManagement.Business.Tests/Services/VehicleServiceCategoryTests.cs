namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleServiceCategoryTests : BusinessTestBase
{
    [Test]
    public async Task Category_replacement_preserves_nonempty_set_and_has_exact_replay()
    {
        var id = GivenVehicle().VehicleId;
        var request = TestData.CategoriesCommand(School, id, 1, ["be"]);

        var result = await Service.ReplaceCategoriesAsync(request, Actor, default);

        Assert.That(result.Resource.Categories, Is.EqualTo(new[] { "BE" }));
        GivenRecorded(RecordedRequests.Single());
        Assert.That((await Service.ReplaceCategoriesAsync(request, Actor, default)).Replayed, Is.True);
        Assert.ThrowsAsync<BadRequestException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, id, 2, [], "category-key-02"),
                Actor,
                default
            )
        );
    }

    [Test]
    public async Task Category_replacement_adds_and_removes_only_the_difference()
    {
        var vehicle = GivenVehicle();
        GivenCategories(vehicle, "BE");
        Catalogue.Setup(x => x.Contains("C")).Returns(true);
        Advance(TimeSpan.FromSeconds(5));

        var result = await Service.ReplaceCategoriesAsync(
            TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["c", "be"]),
            Actor,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(RemovedCategories.Select(x => x.CategoryCode), Is.EqualTo(new[] { "B" }));
            Assert.That(AddedCategories.Select(x => x.CategoryCode), Is.EqualTo(new[] { "C" }));
            Assert.That(AddedCategories.Single().VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(AddedCategories.Single().SchoolId, Is.EqualTo(School));
            Assert.That(result.Resource.Categories, Is.EqualTo(new[] { "BE", "C" }));
            Assert.That(vehicle.Revision, Is.EqualTo(2));
            Assert.That(vehicle.UpdatedAt, Is.EqualTo(DatabaseNow));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Category_replacement_with_the_same_set_changes_no_rows_but_raises_the_revision()
    {
        var vehicle = GivenVehicle();

        var result = await Service.ReplaceCategoriesAsync(
            TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["B"]),
            Actor,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(AddedCategories, Is.Empty);
            Assert.That(RemovedCategories, Is.Empty);
            Assert.That(result.Resource.Revision, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Category_replacement_is_recorded_with_the_expected_revision()
    {
        var vehicle = GivenVehicle();

        var result = await Service.ReplaceCategoriesAsync(
            TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
            Actor,
            default
        );

        var entry = RecordedOperations.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entry.OperationId, Is.EqualTo(result.OperationId));
            Assert.That(entry.CommandName, Is.EqualTo(CommandNames.ReplaceCategories));
            Assert.That(entry.ExpectedVehicleRevision, Is.EqualTo(1));
            Assert.That(entry.ResultingVehicleRevision, Is.EqualTo(2));
            Assert.That(RecordedRequests.Single().CommandName, Is.EqualTo(CommandNames.ReplaceCategories));
            Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, null, Admin) }));
        });
    }

    [TestCase("key")]
    [TestCase("vehicle")]
    [TestCase("revision")]
    [TestCase("no categories")]
    [TestCase("duplicate categories")]
    public void Category_replacement_rejects_an_invalid_argument_before_anyone_is_asked(string invalid)
    {
        var command = TestData.CategoriesCommand(School, GivenVehicle().VehicleId, 1, ["BE"]);
        command = invalid switch
        {
            "key" => command with { IdempotencyKey = "" },
            "vehicle" => command with { VehicleId = Guid.Empty },
            "revision" => command with { ExpectedRevision = 0 },
            "no categories" => command with { Categories = [] },
            "duplicate categories" => command with { Categories = ["BE", "be"] },
            _ => throw new ArgumentOutOfRangeException(nameof(invalid)),
        };

        Assert.ThrowsAsync<BadRequestException>(() => Service.ReplaceCategoriesAsync(command, Actor, default));

        VerifyNobodyWasAsked();
    }

    [Test]
    public void Category_outside_the_catalogue_cannot_be_set()
    {
        var vehicle = GivenVehicle();

        var refused = Assert.ThrowsAsync<UnprocessableEntityException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["C"]),
                Actor,
                default
            )
        );

        Assert.That(refused!.Message, Is.EqualTo(ErrorMessages.CategoryNotSupported));
        VerifyNobodyWasAsked();
    }

    [Test]
    public void Categories_of_an_unknown_vehicle_are_not_found()
    {
        Assert.ThrowsAsync<NotFoundException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, Guid.NewGuid(), 1, ["BE"]),
                Actor,
                default
            )
        );

        VerifyNothingWritten();
    }

    [TestCase(VehicleStatus.Active)]
    [TestCase(VehicleStatus.UnderMaintenance)]
    public void Categories_can_be_replaced_only_while_the_vehicle_is_inactive(VehicleStatus status)
    {
        var vehicle = GivenVehicle(status);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
                Actor,
                default
            )
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.VehicleMustBeInactive));
        VerifyNothingWritten();
    }

    [Test]
    public void Categories_cannot_be_replaced_while_a_state_change_is_in_progress()
    {
        var vehicle = GivenVehicle();
        GivenStateChangeInProgress(vehicle);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
                Actor,
                default
            )
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.StateChangeInProgress));
        VerifyNothingWritten();
    }

    [Test]
    public void Categories_of_a_vehicle_this_service_did_not_create_cannot_be_replaced()
    {
        var vehicle = TestData.Vehicle(School, Branch);
        GivenStored(vehicle);
        GivenCategories(vehicle, "B");

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
                Actor,
                default
            )
        );

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.VehicleOriginNotVerified));
        VerifyNothingWritten();
    }

    [Test]
    public async Task Categories_of_a_deactivated_vehicle_are_replaced_under_its_active_block()
    {
        var vehicle = GivenVehicle(revision: 3);
        var deactivation = GivenDeactivatedBefore(vehicle);
        GivenBlock(deactivation.OperationId, vehicle.VehicleId, deactivation.BlockId);

        var result = await Service.ReplaceCategoriesAsync(
            TestData.CategoriesCommand(School, vehicle.VehicleId, 3, ["BE"]),
            Actor,
            default
        );

        Assert.That(result.Resource.Categories, Is.EquivalentTo(new[] { "BE" }));
        Scheduling.Verify(
            x => x.FindOutcomeAsync(School, deactivation.OperationId, It.IsAny<CancellationToken>()),
            Times.Once
        );
        // Scheduling is asked between a reading and the writing transaction, never inside one that holds a lock.
        Assert.That(Transactions.Select(x => x.Write), Is.EqualTo(new[] { false, false, true }));
    }

    [TestCase(BlockStatuses.Released)]
    [TestCase(BlockStatuses.Rejected)]
    public void Categories_are_not_replaced_when_the_block_is_no_longer_active(string blockStatus)
    {
        var vehicle = GivenVehicle();
        var deactivation = GivenDeactivatedBefore(vehicle);
        GivenBlock(deactivation.OperationId, vehicle.VehicleId, deactivation.BlockId, blockStatus);

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
                Actor,
                default
            )
        );

        Assert.Multiple(() =>
        {
            Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.BlockNotVerified));
            Assert.That(Transactions.Select(x => x.Write), Has.None.True);
        });
        VerifyNothingWritten();
    }

    [Test]
    public void Categories_are_not_replaced_when_Scheduling_knows_no_block_of_the_deactivation()
    {
        var vehicle = GivenVehicle();
        GivenDeactivatedBefore(vehicle);

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
                Actor,
                default
            )
        );

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.BlockNotVerified));
        VerifyNothingWritten();
    }

    [Test]
    public void Categories_are_not_replaced_when_the_vehicle_changed_while_Scheduling_was_asked()
    {
        var vehicle = GivenVehicle();
        var deactivation = GivenDeactivatedBefore(vehicle);
        var block = GivenBlock(deactivation.OperationId, vehicle.VehicleId, deactivation.BlockId);
        // Another command raises the revision between the verification and the writing transaction.
        Scheduling
            .Setup(x => x.FindOutcomeAsync(School, deactivation.OperationId, It.IsAny<CancellationToken>()))
            .Callback(() => GivenStored(TestData.Vehicle(School, Branch, revision: 2, vehicleId: vehicle.VehicleId)))
            .ReturnsAsync(block);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 2, ["BE"]),
                Actor,
                default
            )
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.RevisionConflict));
        VerifyNothingWritten();
    }

    [Test]
    public void Categories_are_not_replaced_when_a_state_change_started_while_Scheduling_was_asked()
    {
        var vehicle = GivenVehicle();
        var deactivation = GivenDeactivatedBefore(vehicle);
        var block = GivenBlock(deactivation.OperationId, vehicle.VehicleId, deactivation.BlockId);
        Scheduling
            .Setup(x => x.FindOutcomeAsync(School, deactivation.OperationId, It.IsAny<CancellationToken>()))
            .Callback(() => GivenStateChangeInProgress(vehicle))
            .ReturnsAsync(block);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
                Actor,
                default
            )
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.StateChangeInProgress));
        VerifyNothingWritten();
    }

    [Test]
    public void Category_replacement_rejects_a_stale_expected_revision()
    {
        var vehicle = GivenVehicle(revision: 2);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
                Actor,
                default
            )
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.RevisionConflict));
        VerifyNothingWritten();
    }

    [Test]
    public async Task Category_replay_is_returned_before_the_vehicle_is_checked()
    {
        var vehicle = GivenVehicle();
        var command = TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]);
        await Service.ReplaceCategoriesAsync(command, Actor, default);
        GivenRecorded(RecordedRequests.Single());
        // The vehicle can no longer be edited, and Scheduling would not confirm any block.
        GivenStored(TestData.Vehicle(School, Branch, VehicleStatus.Active, 3, vehicle.VehicleId));
        Transactions.Clear();

        var replay = await Service.ReplaceCategoriesAsync(command, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Replayed, Is.True);
            Assert.That(replay.Resource.Categories, Is.EqualTo(new[] { "BE" }));
            Assert.That(replay.Resource.Revision, Is.EqualTo(2));
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false) }));
            Assert.That(RecordedOperations, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Category_replay_that_was_saved_while_Scheduling_was_asked_is_returned_unchanged()
    {
        var vehicle = GivenVehicle();
        var command = TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]);
        var saved = new VehicleMutationDto(Guid.NewGuid(), vehicle.ToDto([], []), Replayed: false);
        var record = TestData.CommandRequest(
            School,
            Admin,
            CommandNames.ReplaceCategories,
            command.IdempotencyKey,
            CommandFingerprint.Compute(command with { Categories = ["BE"] }),
            vehicle.VehicleId,
            JsonSerializer.Serialize(saved, StoredJson.Options)
        );
        // The same command, sent twice at once, is recorded by the other request after the first look-up.
        CommandRequests
            .SetupSequence(x =>
                x.FindAsync(
                    School,
                    Admin,
                    CommandNames.ReplaceCategories,
                    command.IdempotencyKey,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((CommandRequest?)null)
            .ReturnsAsync(record);

        var replay = await Service.ReplaceCategoriesAsync(command, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Replayed, Is.True);
            Assert.That(replay.OperationId, Is.EqualTo(saved.OperationId));
            Assert.That(vehicle.Revision, Is.EqualTo(1));
        });
        VerifyNothingWritten();
    }

    [Test]
    public void Category_replacement_needs_a_session_that_is_still_valid_after_Scheduling_was_asked()
    {
        var vehicle = GivenVehicle();
        var deactivation = GivenDeactivatedBefore(vehicle);
        var block = GivenBlock(deactivation.OperationId, vehicle.VehicleId, deactivation.BlockId);
        Scheduling
            .Setup(x => x.FindOutcomeAsync(School, deactivation.OperationId, It.IsAny<CancellationToken>()))
            .Callback(() => Clock.Advance(TimeSpan.FromMinutes(2)))
            .ReturnsAsync(block);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
                Actor,
                default
            )
        );

        Assert.Multiple(() =>
        {
            Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
            Assert.That(Transactions.Select(x => x.Write), Has.None.True);
        });
        VerifyNothingWritten();
    }

    [Test]
    public void Category_replacement_is_not_committed_when_the_session_ends_before_the_command_is_recorded()
    {
        var vehicle = GivenVehicle();
        DatabaseNow = Start.AddMinutes(2);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() =>
            Service.ReplaceCategoriesAsync(
                TestData.CategoriesCommand(School, vehicle.VehicleId, 1, ["BE"]),
                Actor,
                default
            )
        );

        Assert.Multiple(() =>
        {
            Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
            Assert.That(RecordedOperations, Is.Empty);
            Assert.That(RecordedRequests, Is.Empty);
        });
        VerifyCommitted(Times.Never());
    }
}
