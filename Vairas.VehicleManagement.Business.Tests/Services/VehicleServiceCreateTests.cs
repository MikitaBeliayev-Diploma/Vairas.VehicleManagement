namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleServiceCreateTests : BusinessTestBase
{
    [Test]
    public async Task Create_is_atomic_normalized_and_replays_the_original_result()
    {
        var command = TestData.CreateCommand(School, Branch);

        var first = await Service.CreateVehicleAsync(command, Actor, default);

        Assert.That(first.Resource, Has.Property("Status").EqualTo(VehicleStatus.Inactive));
        Assert.That(first.Resource.Categories, Is.EqualTo(new[] { "B" }));
        Assert.That(first.Resource.RegistrationNumber, Is.EqualTo("TEST 123"));
        // Atomic: the vehicle, its category, the journal entry and the idempotency record go into one transaction.
        Assert.That(Transactions, Is.EqualTo(new[] { (School, true) }));
        VerifyCommitted(Times.Once());

        // The vehicle changes later; the repeated command still gets what it returned the first time.
        var created = AddedVehicles.Single();
        GivenStored(TestData.Vehicle(School, Branch, vehicleId: created.VehicleId, model: "Later model"));
        GivenRecorded(RecordedRequests.Single());

        var replay = await Service.CreateVehicleAsync(command, Actor, default);

        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.Resource.Model, Is.EqualTo("Model"));
        Assert.That(RecordedOperations, Has.Count.EqualTo(1));
        Assert.That(
            (await Service.GetVehicleAsync(School, first.Resource.VehicleId, Actor, default)).Model,
            Is.EqualTo("Later model")
        );
    }

    [Test]
    public async Task Changed_idempotent_intent_conflicts_and_unauthorized_replay_is_denied()
    {
        var command = TestData.CreateCommand(School, Branch);
        await Service.CreateVehicleAsync(command, Actor, default);
        GivenRecorded(RecordedRequests.Single());

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.CreateVehicleAsync(command with { Model = "Different" }, Actor, default)
        );
        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.IdempotencyKeyReused));

        GivenSchoolReplies((_, reply) => reply with { Allowed = false });
        Assert.ThrowsAsync<ForbiddenException>(() => Service.CreateVehicleAsync(command, Actor, default));
    }

    [Test]
    public async Task Create_stores_an_inactive_vehicle_with_normalized_fields()
    {
        var result = await Service.CreateVehicleAsync(TestData.CreateCommand(School, Branch), Actor, default);

        var vehicle = AddedVehicles.Single();
        Assert.Multiple(() =>
        {
            Assert.That(vehicle.VehicleId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(vehicle.SchoolId, Is.EqualTo(School));
            Assert.That(vehicle.BranchId, Is.EqualTo(Branch));
            Assert.That(vehicle.RegistrationCountryCode, Is.EqualTo("LT"));
            Assert.That(vehicle.RegistrationNumber, Is.EqualTo("TEST 123"));
            Assert.That(vehicle.Manufacturer, Is.EqualTo("Test"));
            Assert.That(vehicle.Model, Is.EqualTo("Model"));
            Assert.That(vehicle.ManufactureYear, Is.EqualTo((short)2020));
            Assert.That(vehicle.Transmission, Is.EqualTo(Transmission.Manual));
            Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Inactive));
            Assert.That(vehicle.Revision, Is.EqualTo(1));
            Assert.That(vehicle.CreatedAt, Is.EqualTo(DatabaseNow));
            Assert.That(vehicle.UpdatedAt, Is.EqualTo(DatabaseNow));
            Assert.That(result.Resource.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(result.Replayed, Is.False);
        });
    }

    [Test]
    public async Task Create_stores_the_categories_sorted_and_upper_cased()
    {
        var command = TestData.CreateCommand(School, Branch) with { Categories = ["be", "b"] };

        var result = await Service.CreateVehicleAsync(command, Actor, default);

        var vehicle = AddedVehicles.Single();
        Assert.Multiple(() =>
        {
            Assert.That(AddedCategories.Select(x => x.CategoryCode), Is.EqualTo(new[] { "B", "BE" }));
            Assert.That(AddedCategories.Select(x => x.VehicleId), Is.All.EqualTo(vehicle.VehicleId));
            Assert.That(AddedCategories.Select(x => x.SchoolId), Is.All.EqualTo(School));
            Assert.That(result.Resource.Categories, Is.EqualTo(new[] { "B", "BE" }));
        });
    }

    [Test]
    public async Task Create_records_the_command_in_the_journal_and_as_an_idempotency_record()
    {
        var result = await Service.CreateVehicleAsync(TestData.CreateCommand(School, Branch), Actor, default);

        var entry = RecordedOperations.Single();
        var request = RecordedRequests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entry.OperationId, Is.EqualTo(result.OperationId));
            Assert.That(entry.SchoolId, Is.EqualTo(School));
            Assert.That(entry.VehicleId, Is.EqualTo(result.Resource.VehicleId));
            Assert.That(entry.ActorUserId, Is.EqualTo(Admin));
            Assert.That(entry.Channel, Is.EqualTo(Channel.Web));
            Assert.That(entry.CommandName, Is.EqualTo(CommandNames.CreateVehicle));
            Assert.That(entry.ExpectedVehicleRevision, Is.Null);
            Assert.That(entry.ResultingVehicleRevision, Is.EqualTo(1));
            Assert.That(entry.RecordedAt, Is.EqualTo(DatabaseNow));
            Assert.That(request.RequestId, Is.EqualTo(result.OperationId));
            Assert.That(request.SchoolId, Is.EqualTo(School));
            Assert.That(request.ActorUserId, Is.EqualTo(Admin));
            Assert.That(request.IdempotencyKey, Is.EqualTo("create-key-01"));
            Assert.That(request.CommandName, Is.EqualTo(CommandNames.CreateVehicle));
            Assert.That(request.Fingerprint, Is.EqualTo(entry.RequestFingerprint));
            Assert.That(request.VehicleId, Is.EqualTo(result.Resource.VehicleId));
            Assert.That(request.CreatedAt, Is.EqualTo(DatabaseNow));
        });
    }

    [Test]
    public async Task Create_is_authorized_for_the_branch_of_the_vehicle()
    {
        await Service.CreateVehicleAsync(TestData.CreateCommand(School, Branch), Actor, default);

        Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, Branch, Admin) }));
    }

    [TestCase("key")]
    [TestCase("branch")]
    [TestCase("no categories")]
    [TestCase("duplicate categories")]
    [TestCase("year")]
    [TestCase("transmission")]
    [TestCase("country")]
    [TestCase("registration")]
    [TestCase("manufacturer")]
    [TestCase("model")]
    public void Create_rejects_an_invalid_argument_before_anyone_is_asked(string invalid)
    {
        var command = TestData.CreateCommand(School, Branch);
        command = invalid switch
        {
            "key" => command with { IdempotencyKey = "short" },
            "branch" => command with { BranchId = Guid.Empty },
            "no categories" => command with { Categories = [] },
            "duplicate categories" => command with { Categories = ["B", "b"] },
            "year" => command with { ManufactureYear = 1885 },
            "transmission" => command with { Transmission = (Transmission)7 },
            "country" => command with { RegistrationCountryCode = "LTU" },
            "registration" => command with { RegistrationNumber = " " },
            "manufacturer" => command with { Manufacturer = "" },
            "model" => command with { Model = new string('m', VehicleMetadata.ModelMaxLength + 1) },
            _ => throw new ArgumentOutOfRangeException(nameof(invalid)),
        };

        Assert.ThrowsAsync<BadRequestException>(() => Service.CreateVehicleAsync(command, Actor, default));

        VerifyNobodyWasAsked();
    }

    [Test]
    public void Create_rejects_a_category_outside_the_catalogue()
    {
        var command = TestData.CreateCommand(School, Branch) with { Categories = ["B", "C"] };

        var refused = Assert.ThrowsAsync<UnprocessableEntityException>(() =>
            Service.CreateVehicleAsync(command, Actor, default)
        );

        Assert.That(refused!.Message, Is.EqualTo(ErrorMessages.CategoryNotSupported));
        VerifyNobodyWasAsked();
    }

    [Test]
    public void Create_is_denied_to_an_inactive_administrator()
    {
        GivenInactiveUser(Admin);

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Service.CreateVehicleAsync(TestData.CreateCommand(School, Branch), Actor, default)
        );

        Assert.That(Transactions, Is.Empty);
    }

    [Test]
    public void Create_rejects_a_registration_already_used_in_the_school()
    {
        GivenStored(TestData.Vehicle(School, Branch, registrationNumber: "TEST 123"));

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.CreateVehicleAsync(TestData.CreateCommand(School, Branch), Actor, default)
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.RegistrationAlreadyUsed));
        VerifyNothingWritten();
    }

    [Test]
    public void Create_is_not_committed_when_the_session_ends_before_the_command_is_recorded()
    {
        // The database clock is past the confirmation School Management gave for thirty seconds.
        DatabaseNow = Start.AddSeconds(30);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() =>
            Service.CreateVehicleAsync(TestData.CreateCommand(School, Branch), Actor, default)
        );

        Assert.Multiple(() =>
        {
            Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
            Assert.That(RecordedOperations, Is.Empty);
            Assert.That(RecordedRequests, Is.Empty);
        });
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task Create_replay_adds_nothing_and_does_not_look_at_the_registration()
    {
        var command = TestData.CreateCommand(School, Branch);
        var fingerprint = CommandFingerprint.Compute(
            command with
            {
                RegistrationCountryCode = "LT",
                RegistrationNumber = "TEST 123",
                Categories = ["B"],
            }
        );
        var saved = new VehicleMutationDto(
            Guid.NewGuid(),
            TestData.Vehicle(School, Branch).ToDto([], []),
            Replayed: false
        );
        GivenRecorded(
            TestData.CommandRequest(
                School,
                Admin,
                CommandNames.CreateVehicle,
                command.IdempotencyKey,
                fingerprint,
                saved.Resource.VehicleId,
                JsonSerializer.Serialize(saved, StoredJson.Options)
            )
        );

        var replay = await Service.CreateVehicleAsync(command, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Replayed, Is.True);
            Assert.That(replay.OperationId, Is.EqualTo(saved.OperationId));
            Assert.That(replay.Resource.VehicleId, Is.EqualTo(saved.Resource.VehicleId));
        });
        Vehicles.Verify(
            x =>
                x.FindByRegistrationAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        VerifyNothingWritten();
    }
}
