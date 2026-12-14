namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleCommandJournalTests : BusinessTestBase
{
    private const string Key = "journal-key-01";
    private const string Fingerprint = "fingerprint-of-the-command";

    private VehicleCommandContext Command => new(School, Actor, Key, CommandNames.UpdateVehicle, Fingerprint);

    [Test]
    public async Task New_command_has_no_saved_result()
    {
        var saved = await Journal.FindSavedResultAsync(Command, default);

        Assert.That(saved, Is.Null);
        CommandRequests.Verify(
            x => x.FindAsync(School, Admin, CommandNames.UpdateVehicle, Key, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Test]
    public async Task Repeated_command_gets_its_saved_result_marked_as_a_repetition()
    {
        var first = Result();
        GivenRecorded(Record(Fingerprint, JsonSerializer.Serialize(first, StoredJson.Options)));

        var saved = await Journal.FindSavedResultAsync(Command, default);

        Assert.Multiple(() =>
        {
            Assert.That(saved!.Replayed, Is.True);
            Assert.That(saved.OperationId, Is.EqualTo(first.OperationId));
            Assert.That(saved.Resource.VehicleId, Is.EqualTo(first.Resource.VehicleId));
            Assert.That(saved.Resource.Categories, Is.EqualTo(first.Resource.Categories));
            Assert.That(saved.Resource.TeacherAssignments, Is.EqualTo(first.Resource.TeacherAssignments));
        });
    }

    [Test]
    public void Key_that_was_used_for_a_different_command_is_refused()
    {
        GivenRecorded(Record("fingerprint-of-another-command", JsonSerializer.Serialize(Result(), StoredJson.Options)));

        var conflict = Assert.ThrowsAsync<ConflictException>(() => Journal.FindSavedResultAsync(Command, default));

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.IdempotencyKeyReused));
    }

    [Test]
    public void Saved_result_that_holds_nothing_is_reported_as_unavailable()
    {
        GivenRecorded(Record(Fingerprint, "null"));

        Assert.ThrowsAsync<ServiceUnavailableException>(() => Journal.FindSavedResultAsync(Command, default));
    }

    [Test]
    public void Record_adds_the_journal_entry_of_the_command()
    {
        var result = Result(revision: 6);

        Journal.Record(Command, result, expectedRevision: 5, Start.AddSeconds(3));

        var entry = RecordedOperations.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entry.OperationId, Is.EqualTo(result.OperationId));
            Assert.That(entry.SchoolId, Is.EqualTo(School));
            Assert.That(entry.VehicleId, Is.EqualTo(result.Resource.VehicleId));
            Assert.That(entry.ActorUserId, Is.EqualTo(Admin));
            Assert.That(entry.ActorService, Is.Null);
            Assert.That(entry.Channel, Is.EqualTo(Channel.Web));
            Assert.That(entry.CommandName, Is.EqualTo(CommandNames.UpdateVehicle));
            Assert.That(entry.RequestFingerprint, Is.EqualTo(Fingerprint));
            Assert.That(entry.ExpectedVehicleRevision, Is.EqualTo(5));
            Assert.That(entry.ResultingVehicleRevision, Is.EqualTo(6));
            Assert.That(entry.Reason, Is.Null);
            Assert.That(entry.RecordedAt, Is.EqualTo(Start.AddSeconds(3)));
        });
    }

    [Test]
    public void Record_adds_the_idempotency_record_with_the_result_as_json()
    {
        var result = Result();

        Journal.Record(Command, result, expectedRevision: null, Start.AddSeconds(3));

        var request = RecordedRequests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(request.RequestId, Is.EqualTo(result.OperationId));
            Assert.That(request.SchoolId, Is.EqualTo(School));
            Assert.That(request.ActorUserId, Is.EqualTo(Admin));
            Assert.That(request.IdempotencyKey, Is.EqualTo(Key));
            Assert.That(request.CommandName, Is.EqualTo(CommandNames.UpdateVehicle));
            Assert.That(request.Fingerprint, Is.EqualTo(Fingerprint));
            Assert.That(request.VehicleId, Is.EqualTo(result.Resource.VehicleId));
            Assert.That(request.ResponseJson, Is.EqualTo(JsonSerializer.Serialize(result, StoredJson.Options)));
            Assert.That(request.CreatedAt, Is.EqualTo(Start.AddSeconds(3)));
            Assert.That(RecordedOperations.Single().ExpectedVehicleRevision, Is.Null);
        });
    }

    [Test]
    public async Task Recorded_result_is_what_a_repetition_of_the_command_gets()
    {
        var result = Result();
        Journal.Record(Command, result, expectedRevision: 1, Start);
        GivenRecorded(RecordedRequests.Single());

        var saved = await Journal.FindSavedResultAsync(Command, default);

        Assert.Multiple(() =>
        {
            Assert.That(saved!.OperationId, Is.EqualTo(result.OperationId));
            Assert.That(saved.Replayed, Is.True);
            Assert.That(saved.Resource.Revision, Is.EqualTo(result.Resource.Revision));
        });
    }

    private VehicleMutationDto Result(long revision = 2)
    {
        var vehicle = TestData.Vehicle(School, Branch, revision: revision);
        var resource = vehicle.ToDto(
            [TestData.Category(vehicle, "B")],
            [TestData.Assignment(vehicle, Teacher, Guid.NewGuid(), Start)]
        );
        return new(Guid.NewGuid(), resource, Replayed: false);
    }

    private CommandRequest Record(string fingerprint, string responseJson)
    {
        return TestData.CommandRequest(
            School,
            Admin,
            CommandNames.UpdateVehicle,
            Key,
            fingerprint,
            Guid.NewGuid(),
            responseJson
        );
    }
}
