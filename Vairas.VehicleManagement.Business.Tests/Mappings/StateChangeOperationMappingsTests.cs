namespace Vairas.VehicleManagement.Business.Tests.Mappings;

[TestFixture, Category("Unit")]
public sealed class StateChangeOperationMappingsTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void Operation_maps_what_a_client_may_see()
    {
        var vehicle = TestData.Vehicle(Guid.NewGuid(), Guid.NewGuid());
        var blockId = Guid.NewGuid();
        var operation = TestData.StateChange(
            vehicle,
            StateChangeType.Deactivate,
            SagaStatus.Rejected,
            Guid.NewGuid(),
            At,
            blockId: blockId,
            errorCode: "FUTURE_LESSONS_EXIST"
        );

        var dto = operation.ToDto();

        Assert.That(
            dto,
            Is.EqualTo(
                new StateChangeOperationDto(
                    operation.OperationId,
                    vehicle.VehicleId,
                    StateChangeType.Deactivate,
                    SagaStatus.Rejected,
                    blockId,
                    ResultVehicleStatus: null,
                    "FUTURE_LESSONS_EXIST",
                    At,
                    At
                )
            )
        );
    }

    [TestCase(SagaStatus.Pending, false)]
    [TestCase(SagaStatus.Blocking, false)]
    [TestCase(SagaStatus.SchedulingBlocked, false)]
    [TestCase(SagaStatus.ApplyingVehicleState, false)]
    [TestCase(SagaStatus.ReleasingBlock, false)]
    [TestCase(SagaStatus.NeedsRecovery, false)]
    [TestCase(SagaStatus.Completed, true)]
    [TestCase(SagaStatus.Rejected, true)]
    public void Only_a_completed_or_rejected_operation_is_finished(SagaStatus status, bool finished)
    {
        var vehicle = TestData.Vehicle(Guid.NewGuid(), Guid.NewGuid());
        var operation = TestData.StateChange(vehicle, StateChangeType.Reactivate, status, Guid.NewGuid(), At);

        Assert.That(operation.ToDto().IsFinished, Is.EqualTo(finished));
    }
}
