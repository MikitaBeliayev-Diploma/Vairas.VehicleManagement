namespace Vairas.VehicleManagement.Business.Tests.Events;

[TestFixture, Category("Unit")]
public sealed class VehicleStatusChangedEventFactoryTests
{
    private static readonly Guid School = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Branch = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Admin = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid VehicleId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly DateTimeOffset EffectiveAt = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    // Other services read these events from the bus: the names and the order of the properties are the contract.
    [Test]
    public void Active_vehicle_is_announced_as_activated_without_a_reason()
    {
        var vehicle = TestData.Vehicle(School, Branch, VehicleStatus.Active, revision: 2, VehicleId);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Reactivate,
            SagaStatus.Completed,
            Admin,
            EffectiveAt
        );

        var message = VehicleStatusChangedEventFactory.Create(operation, vehicle, EffectiveAt);

        Assert.Multiple(() =>
        {
            Assert.That(message.EventType, Is.EqualTo("VehicleActivated"));
            Assert.That(
                message.PayloadJson,
                Is.EqualTo(
                    "{\"schoolId\":\"11111111-1111-1111-1111-111111111111\","
                        + "\"branchId\":\"22222222-2222-2222-2222-222222222222\","
                        + "\"vehicleId\":\"66666666-6666-6666-6666-666666666666\","
                        + "\"effectiveAt\":\"2026-11-24T10:00:00+00:00\"}"
                )
            );
        });
    }

    [Test]
    public void Inactive_vehicle_is_announced_as_deactivated_with_the_reason_of_the_request()
    {
        var vehicle = TestData.Vehicle(School, Branch, VehicleStatus.Inactive, revision: 3, VehicleId);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Deactivate,
            SagaStatus.Completed,
            Admin,
            EffectiveAt
        );

        var message = VehicleStatusChangedEventFactory.Create(operation, vehicle, EffectiveAt);

        Assert.Multiple(() =>
        {
            Assert.That(message.EventType, Is.EqualTo("VehicleDeactivated"));
            Assert.That(
                message.PayloadJson,
                Is.EqualTo(
                    "{\"schoolId\":\"11111111-1111-1111-1111-111111111111\","
                        + "\"branchId\":\"22222222-2222-2222-2222-222222222222\","
                        + "\"vehicleId\":\"66666666-6666-6666-6666-666666666666\","
                        + "\"effectiveAt\":\"2026-11-24T10:00:00+00:00\","
                        + "\"reason\":\"Planned test change\"}"
                )
            );
        });
    }

    [Test]
    public void Message_carries_the_revision_of_the_vehicle_and_is_due_at_once()
    {
        var vehicle = TestData.Vehicle(School, Branch, VehicleStatus.Active, revision: 9, VehicleId);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Reactivate,
            SagaStatus.Completed,
            Admin,
            EffectiveAt.AddDays(-1)
        );

        var message = VehicleStatusChangedEventFactory.Create(operation, vehicle, EffectiveAt);

        Assert.Multiple(() =>
        {
            Assert.That(message.MessageId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(message.SchoolId, Is.EqualTo(School));
            Assert.That(message.VehicleId, Is.EqualTo(VehicleId));
            Assert.That(message.AggregateVersion, Is.EqualTo(9));
            Assert.That(message.CorrelationId, Is.EqualTo(TestData.CorrelationId));
            Assert.That(message.OccurredAt, Is.EqualTo(EffectiveAt));
            Assert.That(message.NextAttemptAt, Is.EqualTo(EffectiveAt));
            Assert.That(message.Attempts, Is.Zero);
            Assert.That(message.LeaseToken, Is.Null);
            Assert.That(message.LeaseUntil, Is.Null);
            Assert.That(message.PublishedAt, Is.Null);
        });
    }

    [Test]
    public void Every_message_gets_its_own_identifier()
    {
        var vehicle = TestData.Vehicle(School, Branch, VehicleStatus.Active, revision: 2, VehicleId);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Reactivate,
            SagaStatus.Completed,
            Admin,
            EffectiveAt
        );

        var first = VehicleStatusChangedEventFactory.Create(operation, vehicle, EffectiveAt);
        var second = VehicleStatusChangedEventFactory.Create(operation, vehicle, EffectiveAt);

        Assert.That(second.MessageId, Is.Not.EqualTo(first.MessageId));
    }

    [Test]
    public void Vehicle_under_maintenance_is_announced_as_deactivated()
    {
        var vehicle = TestData.Vehicle(School, Branch, VehicleStatus.UnderMaintenance, revision: 2, VehicleId);
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Deactivate,
            SagaStatus.Completed,
            Admin,
            EffectiveAt
        );

        var message = VehicleStatusChangedEventFactory.Create(operation, vehicle, EffectiveAt);

        Assert.That(message.EventType, Is.EqualTo(VehicleEventTypes.VehicleDeactivated));
    }
}
