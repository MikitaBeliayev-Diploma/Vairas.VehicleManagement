namespace Vairas.VehicleManagement.Business.Tests.Mappings;

[TestFixture, Category("Unit")]
public sealed class VehicleMappingsTests
{
    private static readonly Guid School = Guid.NewGuid();
    private static readonly Guid Branch = Guid.NewGuid();
    private static readonly DateTimeOffset AssignedAt = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void Vehicle_maps_every_field_to_the_dto()
    {
        var vehicle = TestData.Vehicle(School, Branch, VehicleStatus.Active, revision: 7);

        var dto = vehicle.ToDto([], []);

        Assert.Multiple(() =>
        {
            Assert.That(dto.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(dto.SchoolId, Is.EqualTo(School));
            Assert.That(dto.BranchId, Is.EqualTo(Branch));
            Assert.That(dto.RegistrationCountryCode, Is.EqualTo("LT"));
            Assert.That(dto.RegistrationNumber, Is.EqualTo("TEST 123"));
            Assert.That(dto.Manufacturer, Is.EqualTo("Test"));
            Assert.That(dto.Model, Is.EqualTo("Model"));
            Assert.That(dto.ManufactureYear, Is.EqualTo((short)2020));
            Assert.That(dto.Transmission, Is.EqualTo(Transmission.Manual));
            Assert.That(dto.Status, Is.EqualTo(VehicleStatus.Active));
            Assert.That(dto.Revision, Is.EqualTo(7));
            Assert.That(dto.Categories, Is.Empty);
            Assert.That(dto.TeacherAssignments, Is.Empty);
        });
    }

    [Test]
    public void Categories_are_listed_in_ordinal_order()
    {
        var vehicle = TestData.Vehicle(School, Branch);

        var dto = vehicle.ToDto(
            [TestData.Category(vehicle, "C1E"), TestData.Category(vehicle, "BE"), TestData.Category(vehicle, "B")],
            []
        );

        Assert.That(dto.Categories, Is.EqualTo(new[] { "B", "BE", "C1E" }));
    }

    [Test]
    public void Teacher_assignments_are_listed_by_teacher_identifier()
    {
        var vehicle = TestData.Vehicle(School, Branch);
        var teachers = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() }.Order().ToArray();
        var memberships = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };

        var dto = vehicle.ToDto(
            [],
            [
                TestData.Assignment(vehicle, teachers[2], memberships[2], AssignedAt.AddHours(2)),
                TestData.Assignment(vehicle, teachers[0], memberships[0], AssignedAt),
                TestData.Assignment(vehicle, teachers[1], memberships[1], AssignedAt.AddHours(1)),
            ]
        );

        Assert.That(
            dto.TeacherAssignments,
            Is.EqualTo(
                new[]
                {
                    new TeacherAssignmentDto(teachers[0], memberships[0], AssignedAt),
                    new TeacherAssignmentDto(teachers[1], memberships[1], AssignedAt.AddHours(1)),
                    new TeacherAssignmentDto(teachers[2], memberships[2], AssignedAt.AddHours(2)),
                }
            )
        );
    }
}
