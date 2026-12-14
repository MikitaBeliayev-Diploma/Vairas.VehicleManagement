namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleServiceUpdateTests : BusinessTestBase
{
    [Test]
    public async Task Metadata_update_is_revision_checked_and_replay_preserves_result()
    {
        var id = GivenVehicle().VehicleId;
        var update = TestData.UpdateCommand(School, id, 1);

        var result = await Service.UpdateVehicleAsync(update, Actor, default);

        Assert.That(result.Resource.Revision, Is.EqualTo(2));
        GivenRecorded(RecordedRequests.Single());
        Assert.That((await Service.UpdateVehicleAsync(update, Actor, default)).Replayed, Is.True);
        var stale = Assert.ThrowsAsync<ConflictException>(() =>
            Service.UpdateVehicleAsync(update with { IdempotencyKey = "update-key-02" }, Actor, default)
        );
        Assert.That(stale!.Message, Is.EqualTo(ErrorMessages.RevisionConflict));
    }

    [Test]
    public async Task Update_replaces_the_descriptive_fields_and_raises_the_revision()
    {
        var vehicle = GivenVehicle();
        var command = TestData.UpdateCommand(School, vehicle.VehicleId, 1) with
        {
            RegistrationCountryCode = "lv",
            RegistrationNumber = " next123 ",
            Manufacturer = " Factory ",
            Model = " Next ",
        };
        Advance(TimeSpan.FromSeconds(5));

        var result = await Service.UpdateVehicleAsync(command, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(vehicle.RegistrationCountryCode, Is.EqualTo("LV"));
            Assert.That(vehicle.RegistrationNumber, Is.EqualTo("NEXT123"));
            Assert.That(vehicle.Manufacturer, Is.EqualTo("Factory"));
            Assert.That(vehicle.Model, Is.EqualTo("Next"));
            Assert.That(vehicle.ManufactureYear, Is.EqualTo((short)2021));
            Assert.That(vehicle.Transmission, Is.EqualTo(Transmission.Automatic));
            Assert.That(vehicle.Revision, Is.EqualTo(2));
            Assert.That(vehicle.UpdatedAt, Is.EqualTo(DatabaseNow));
            Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Inactive));
            Assert.That(result.Resource.Model, Is.EqualTo("Next"));
            Assert.That(result.Resource.Categories, Is.EqualTo(new[] { "B" }));
            Assert.That(result.Replayed, Is.False);
            Assert.That(Transactions, Is.EqualTo(new[] { (School, true) }));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Update_records_the_expected_and_the_resulting_revision()
    {
        var vehicle = GivenVehicle(revision: 4);

        var result = await Service.UpdateVehicleAsync(
            TestData.UpdateCommand(School, vehicle.VehicleId, 4),
            Actor,
            default
        );

        var entry = RecordedOperations.Single();
        var request = RecordedRequests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entry.OperationId, Is.EqualTo(result.OperationId));
            Assert.That(entry.CommandName, Is.EqualTo(CommandNames.UpdateVehicle));
            Assert.That(entry.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(entry.ExpectedVehicleRevision, Is.EqualTo(4));
            Assert.That(entry.ResultingVehicleRevision, Is.EqualTo(5));
            Assert.That(request.RequestId, Is.EqualTo(result.OperationId));
            Assert.That(request.CommandName, Is.EqualTo(CommandNames.UpdateVehicle));
            Assert.That(request.IdempotencyKey, Is.EqualTo("update-key-01"));
        });
    }

    [Test]
    public async Task Update_is_authorized_for_the_school_without_a_branch()
    {
        var vehicle = GivenVehicle();

        await Service.UpdateVehicleAsync(TestData.UpdateCommand(School, vehicle.VehicleId, 1), Actor, default);

        Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, null, Admin) }));
    }

    [Test]
    public async Task Update_is_allowed_while_the_vehicle_is_active()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);

        var result = await Service.UpdateVehicleAsync(
            TestData.UpdateCommand(School, vehicle.VehicleId, 1),
            Actor,
            default
        );

        Assert.That(result.Resource.Status, Is.EqualTo(VehicleStatus.Active));
        Assert.That(result.Resource.Revision, Is.EqualTo(2));
    }

    [TestCase("key")]
    [TestCase("vehicle")]
    [TestCase("revision")]
    [TestCase("year")]
    [TestCase("transmission")]
    [TestCase("country")]
    [TestCase("registration")]
    [TestCase("manufacturer")]
    [TestCase("model")]
    public void Update_rejects_an_invalid_argument_before_anyone_is_asked(string invalid)
    {
        var command = TestData.UpdateCommand(School, GivenVehicle().VehicleId, 1);
        command = invalid switch
        {
            "key" => command with { IdempotencyKey = "bad key with spaces" },
            "vehicle" => command with { VehicleId = Guid.Empty },
            "revision" => command with { ExpectedRevision = 0 },
            "year" => command with { ManufactureYear = 2030 },
            "transmission" => command with { Transmission = (Transmission)(-1) },
            "country" => command with { RegistrationCountryCode = "1" },
            "registration" => command with
            {
                RegistrationNumber = new string('A', VehicleMetadata.RegistrationNumberMaxLength + 1),
            },
            "manufacturer" => command with { Manufacturer = "\t" },
            "model" => command with { Model = "" },
            _ => throw new ArgumentOutOfRangeException(nameof(invalid)),
        };

        Assert.ThrowsAsync<BadRequestException>(() => Service.UpdateVehicleAsync(command, Actor, default));

        VerifyNobodyWasAsked();
    }

    [Test]
    public void Update_of_an_unknown_vehicle_is_not_found()
    {
        Assert.ThrowsAsync<NotFoundException>(() =>
            Service.UpdateVehicleAsync(TestData.UpdateCommand(School, Guid.NewGuid(), 1), Actor, default)
        );

        VerifyNothingWritten();
    }

    [Test]
    public void Update_is_refused_while_a_state_change_is_in_progress()
    {
        var vehicle = GivenVehicle();
        GivenStateChangeInProgress(vehicle);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.UpdateVehicleAsync(TestData.UpdateCommand(School, vehicle.VehicleId, 1), Actor, default)
        );

        Assert.Multiple(() =>
        {
            Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.StateChangeInProgress));
            Assert.That(vehicle.Model, Is.EqualTo("Model"));
            Assert.That(vehicle.Revision, Is.EqualTo(1));
        });
        VerifyNothingWritten();
    }

    [Test]
    public void Update_rejects_a_stale_revision()
    {
        var vehicle = GivenVehicle(revision: 3);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.UpdateVehicleAsync(TestData.UpdateCommand(School, vehicle.VehicleId, 2), Actor, default)
        );

        Assert.Multiple(() =>
        {
            Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.RevisionConflict));
            Assert.That(vehicle.Model, Is.EqualTo("Model"));
            Assert.That(vehicle.Revision, Is.EqualTo(3));
        });
        VerifyNothingWritten();
    }

    [Test]
    public void Update_rejects_a_registration_of_another_vehicle()
    {
        var vehicle = GivenVehicle();
        GivenStored(TestData.Vehicle(School, Branch, registrationNumber: "NEXT123"));

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.UpdateVehicleAsync(TestData.UpdateCommand(School, vehicle.VehicleId, 1), Actor, default)
        );

        Assert.Multiple(() =>
        {
            Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.RegistrationAlreadyUsed));
            Assert.That(vehicle.RegistrationNumber, Is.EqualTo("TEST 123"));
            Assert.That(vehicle.Revision, Is.EqualTo(1));
        });
        VerifyNothingWritten();
    }

    [Test]
    public async Task Update_may_keep_the_registration_of_the_same_vehicle()
    {
        var vehicle = GivenVehicle();
        var command = TestData.UpdateCommand(School, vehicle.VehicleId, 1) with { RegistrationNumber = "TEST 123" };

        var result = await Service.UpdateVehicleAsync(command, Actor, default);

        Assert.That(result.Resource.RegistrationNumber, Is.EqualTo("TEST 123"));
        Assert.That(result.Resource.Revision, Is.EqualTo(2));
    }

    [Test]
    public async Task Update_replay_is_returned_even_while_a_state_change_is_in_progress()
    {
        var vehicle = GivenVehicle();
        var command = TestData.UpdateCommand(School, vehicle.VehicleId, 1);
        await Service.UpdateVehicleAsync(command, Actor, default);
        GivenRecorded(RecordedRequests.Single());
        GivenStateChangeInProgress(vehicle);

        var replay = await Service.UpdateVehicleAsync(command, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Replayed, Is.True);
            Assert.That(replay.Resource.Revision, Is.EqualTo(2));
            Assert.That(vehicle.Revision, Is.EqualTo(2));
            Assert.That(RecordedOperations, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Update_key_reused_for_other_values_is_a_conflict()
    {
        var vehicle = GivenVehicle();
        var command = TestData.UpdateCommand(School, vehicle.VehicleId, 1);
        await Service.UpdateVehicleAsync(command, Actor, default);
        GivenRecorded(RecordedRequests.Single());

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.UpdateVehicleAsync(command with { Model = "Other" }, Actor, default)
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.IdempotencyKeyReused));
    }

    [Test]
    public void Update_is_not_committed_when_the_session_ends_before_the_command_is_recorded()
    {
        var vehicle = GivenVehicle();
        DatabaseNow = Start.AddMinutes(2);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() =>
            Service.UpdateVehicleAsync(TestData.UpdateCommand(School, vehicle.VehicleId, 1), Actor, default)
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
