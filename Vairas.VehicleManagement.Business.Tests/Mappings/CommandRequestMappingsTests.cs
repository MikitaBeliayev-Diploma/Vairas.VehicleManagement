namespace Vairas.VehicleManagement.Business.Tests.Mappings;

[TestFixture, Category("Unit")]
public sealed class CommandRequestMappingsTests
{
    [Test]
    public void Saved_result_is_returned_as_a_repetition_with_its_content_unchanged()
    {
        var vehicle = TestData.Vehicle(Guid.NewGuid(), Guid.NewGuid(), revision: 3);
        var saved = new VehicleMutationDto(
            Guid.NewGuid(),
            vehicle.ToDto([TestData.Category(vehicle, "B")], []),
            Replayed: false
        );

        var replayed = Request(JsonSerializer.Serialize(saved, StoredJson.Options)).ToReplayedDto();

        Assert.Multiple(() =>
        {
            Assert.That(replayed.Replayed, Is.True);
            Assert.That(replayed.OperationId, Is.EqualTo(saved.OperationId));
            Assert.That(replayed.Resource.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(replayed.Resource.Revision, Is.EqualTo(3));
            Assert.That(replayed.Resource.Status, Is.EqualTo(VehicleStatus.Inactive));
            Assert.That(replayed.Resource.Categories, Is.EqualTo(new[] { "B" }));
            Assert.That(replayed.Resource.TeacherAssignments, Is.Empty);
        });
    }

    [Test]
    public void Saved_result_that_holds_null_cannot_be_replayed()
    {
        Assert.Throws<ServiceUnavailableException>(() => Request("null").ToReplayedDto());
    }

    [Test]
    public void Saved_result_with_a_numeric_enum_is_not_read()
    {
        // Enums are stored by name; a number would mean the row was not written by this service.
        var vehicle = TestData.Vehicle(Guid.NewGuid(), Guid.NewGuid());
        var saved = new VehicleMutationDto(Guid.NewGuid(), vehicle.ToDto([], []), Replayed: false);
        var json = JsonSerializer.Serialize(saved, StoredJson.Options).Replace("\"Inactive\"", "1");

        Assert.Throws<JsonException>(() => Request(json).ToReplayedDto());
    }

    private static CommandRequest Request(string responseJson)
    {
        return TestData.CommandRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            CommandNames.UpdateVehicle,
            "mapping-key-01",
            TestData.Fingerprint,
            Guid.NewGuid(),
            responseJson
        );
    }
}
