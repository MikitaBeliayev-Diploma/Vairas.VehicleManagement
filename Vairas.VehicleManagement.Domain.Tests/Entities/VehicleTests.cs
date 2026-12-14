namespace Vairas.VehicleManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class VehicleTests
{
    private static readonly DateTimeOffset Created = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    private static Vehicle NewVehicle()
    {
        return new()
        {
            VehicleId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            BranchId = Guid.NewGuid(),
            RegistrationCountryCode = "LT",
            RegistrationNumber = "TEST 123",
            Manufacturer = "Test",
            Model = "Model",
            ManufactureYear = 2020,
            Transmission = Transmission.Manual,
            CreatedAt = Created,
            UpdatedAt = Created,
        };
    }

    [Test]
    public void New_vehicle_is_inactive_at_its_first_revision()
    {
        var vehicle = NewVehicle();

        Assert.Multiple(() =>
        {
            Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Inactive));
            Assert.That(vehicle.Revision, Is.EqualTo(1));
        });
    }

    [Test]
    public void Changing_the_details_replaces_every_descriptive_field_and_raises_the_revision()
    {
        var vehicle = NewVehicle();
        var changedAt = Created.AddHours(1);

        vehicle.ChangeDetails("LV", "NEXT 1", "Factory", "Next", 2021, Transmission.Automatic, changedAt);

        Assert.Multiple(() =>
        {
            Assert.That(vehicle.RegistrationCountryCode, Is.EqualTo("LV"));
            Assert.That(vehicle.RegistrationNumber, Is.EqualTo("NEXT 1"));
            Assert.That(vehicle.Manufacturer, Is.EqualTo("Factory"));
            Assert.That(vehicle.Model, Is.EqualTo("Next"));
            Assert.That(vehicle.ManufactureYear, Is.EqualTo((short)2021));
            Assert.That(vehicle.Transmission, Is.EqualTo(Transmission.Automatic));
            Assert.That(vehicle.Revision, Is.EqualTo(2));
            Assert.That(vehicle.UpdatedAt, Is.EqualTo(changedAt));
            Assert.That(vehicle.CreatedAt, Is.EqualTo(Created));
        });
    }

    [Test]
    public void Changing_the_details_keeps_the_status()
    {
        var vehicle = NewVehicle();
        vehicle.ChangeStatus(VehicleStatus.Active, Created);

        vehicle.ChangeDetails("LV", "NEXT 1", "Factory", "Next", 2021, Transmission.Automatic, Created.AddHours(1));

        Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Active));
    }

    [Test]
    public void Changing_the_status_raises_the_revision()
    {
        var vehicle = NewVehicle();
        var changedAt = Created.AddHours(1);

        vehicle.ChangeStatus(VehicleStatus.Active, changedAt);

        Assert.Multiple(() =>
        {
            Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Active));
            Assert.That(vehicle.Revision, Is.EqualTo(2));
            Assert.That(vehicle.UpdatedAt, Is.EqualTo(changedAt));
        });
    }

    [Test]
    public void A_change_of_categories_or_teachers_raises_the_revision_and_nothing_else()
    {
        var vehicle = NewVehicle();
        var changedAt = Created.AddHours(1);

        vehicle.MarkChanged(changedAt);

        Assert.Multiple(() =>
        {
            Assert.That(vehicle.Revision, Is.EqualTo(2));
            Assert.That(vehicle.UpdatedAt, Is.EqualTo(changedAt));
            Assert.That(vehicle.Status, Is.EqualTo(VehicleStatus.Inactive));
            Assert.That(vehicle.RegistrationNumber, Is.EqualTo("TEST 123"));
        });
    }
}
