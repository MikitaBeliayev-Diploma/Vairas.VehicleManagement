namespace Vairas.VehicleManagement.Business.Tests.Services;

/// <summary>
/// What a fingerprint binds and what it ignores. The exact canonical form of every command is pinned by
/// <see cref="PersistedFormatTests"/>.
/// </summary>
[TestFixture, Category("Unit")]
public sealed class CommandFingerprintTests
{
    private static readonly Guid School = Guid.NewGuid();
    private static readonly Guid Branch = Guid.NewGuid();
    private static readonly Guid VehicleId = Guid.NewGuid();
    private static readonly Guid Teacher = Guid.NewGuid();

    [Test]
    public void Fingerprint_is_a_lower_case_sha256_in_hex()
    {
        var fingerprint = CommandFingerprint.Compute(TestData.CreateCommand(School, Branch));

        Assert.That(fingerprint, Does.Match("^[0-9a-f]{64}$"));
        Assert.That(fingerprint, Has.Length.LessThanOrEqualTo(CommandRequestMetadata.FingerprintMaxLength));
    }

    [Test]
    public void Create_fingerprint_ignores_the_key_and_binds_every_argument()
    {
        var command = TestData.CreateCommand(School, Branch);
        var fingerprint = CommandFingerprint.Compute(command);

        Assert.Multiple(() =>
        {
            Assert.That(
                CommandFingerprint.Compute(command with { IdempotencyKey = "another-key" }),
                Is.EqualTo(fingerprint)
            );
            Assert.That(CommandFingerprint.Compute(command with { Categories = ["b"] }), Is.EqualTo(fingerprint));
            Assert.That(
                CommandFingerprint.Compute(command with { SchoolId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { BranchId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { RegistrationCountryCode = "LV" }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { RegistrationNumber = "OTHER" }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { Manufacturer = "Other" }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(CommandFingerprint.Compute(command with { Model = "Other" }), Is.Not.EqualTo(fingerprint));
            Assert.That(
                CommandFingerprint.Compute(command with { ManufactureYear = 2021 }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { Transmission = Transmission.Automatic }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { Categories = ["b", "be"] }),
                Is.Not.EqualTo(fingerprint)
            );
        });
    }

    [Test]
    public void Update_fingerprint_ignores_the_key_and_binds_every_argument()
    {
        var command = TestData.UpdateCommand(School, VehicleId, 1);
        var fingerprint = CommandFingerprint.Compute(command);

        Assert.Multiple(() =>
        {
            Assert.That(
                CommandFingerprint.Compute(command with { IdempotencyKey = "another-key" }),
                Is.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { SchoolId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { VehicleId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(CommandFingerprint.Compute(command with { ExpectedRevision = 2 }), Is.Not.EqualTo(fingerprint));
            Assert.That(
                CommandFingerprint.Compute(command with { RegistrationCountryCode = "LV" }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { RegistrationNumber = "OTHER" }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { Manufacturer = "Other" }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(CommandFingerprint.Compute(command with { Model = "Other" }), Is.Not.EqualTo(fingerprint));
            Assert.That(
                CommandFingerprint.Compute(command with { ManufactureYear = 2020 }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { Transmission = Transmission.Manual }),
                Is.Not.EqualTo(fingerprint)
            );
        });
    }

    [Test]
    public void Category_fingerprint_binds_the_vehicle_the_revision_and_the_categories()
    {
        var command = TestData.CategoriesCommand(School, VehicleId, 1, ["B"]);
        var fingerprint = CommandFingerprint.Compute(command);

        Assert.Multiple(() =>
        {
            Assert.That(
                CommandFingerprint.Compute(command with { IdempotencyKey = "another-key" }),
                Is.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { SchoolId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { VehicleId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(CommandFingerprint.Compute(command with { ExpectedRevision = 2 }), Is.Not.EqualTo(fingerprint));
            Assert.That(CommandFingerprint.Compute(command with { Categories = ["BE"] }), Is.Not.EqualTo(fingerprint));
        });
    }

    [Test]
    public void Teacher_fingerprint_binds_the_vehicle_the_revision_and_the_teachers()
    {
        var command = TestData.TeachersCommand(School, VehicleId, 1, [Teacher]);
        var fingerprint = CommandFingerprint.Compute(command);

        Assert.Multiple(() =>
        {
            Assert.That(
                CommandFingerprint.Compute(command with { IdempotencyKey = "another-key" }),
                Is.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { SchoolId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { VehicleId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(CommandFingerprint.Compute(command with { ExpectedRevision = 2 }), Is.Not.EqualTo(fingerprint));
            Assert.That(CommandFingerprint.Compute(command with { TeacherIds = [] }), Is.Not.EqualTo(fingerprint));
            Assert.That(
                CommandFingerprint.Compute(command with { TeacherIds = [Guid.NewGuid()] }),
                Is.Not.EqualTo(fingerprint)
            );
        });
    }

    [Test]
    public void State_change_fingerprint_ignores_the_key_and_the_correlation_and_binds_the_request()
    {
        var command = TestData.StateChangeCommand(School, VehicleId, StateChangeType.Deactivate, 1);
        var fingerprint = CommandFingerprint.Compute(command);

        Assert.Multiple(() =>
        {
            Assert.That(
                CommandFingerprint.Compute(command with { IdempotencyKey = "another-key" }),
                Is.EqualTo(fingerprint)
            );
            Assert.That(CommandFingerprint.Compute(command with { CorrelationId = "retry" }), Is.EqualTo(fingerprint));
            Assert.That(
                CommandFingerprint.Compute(command with { SchoolId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { VehicleId = Guid.NewGuid() }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { OperationType = StateChangeType.Reactivate }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(
                CommandFingerprint.Compute(command with { ExpectedVehicleRevision = 2 }),
                Is.Not.EqualTo(fingerprint)
            );
            Assert.That(CommandFingerprint.Compute(command with { Reason = "Other" }), Is.Not.EqualTo(fingerprint));
        });
    }

    [Test]
    public void Commands_of_different_kinds_with_the_same_arguments_have_different_fingerprints()
    {
        var categories = TestData.CategoriesCommand(School, VehicleId, 1, []);
        var teachers = TestData.TeachersCommand(School, VehicleId, 1, []);

        Assert.That(CommandFingerprint.Compute(categories), Is.Not.EqualTo(CommandFingerprint.Compute(teachers)));
    }

    [Test]
    public void New_key_and_a_key_repeated_for_the_same_command_are_accepted()
    {
        var prior = TestData.CommandRequest(
            School,
            Guid.NewGuid(),
            CommandNames.UpdateVehicle,
            "key-0001",
            "same",
            VehicleId,
            null
        );

        Assert.DoesNotThrow(() => CommandFingerprint.RequireSameCommand(null, "same"));
        Assert.DoesNotThrow(() => CommandFingerprint.RequireSameCommand(prior, "same"));
    }

    [Test]
    public void Key_repeated_for_a_different_command_is_a_conflict()
    {
        var prior = TestData.CommandRequest(
            School,
            Guid.NewGuid(),
            CommandNames.UpdateVehicle,
            "key-0001",
            "same",
            VehicleId,
            null
        );

        var conflict = Assert.Throws<ConflictException>(() => CommandFingerprint.RequireSameCommand(prior, "other"));

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.IdempotencyKeyReused));
    }
}
