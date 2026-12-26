namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleBlockVerifierTests : BusinessTestBase
{
    [Test]
    public async Task Vehicle_created_here_and_never_activated_has_no_blocking_deactivation()
    {
        var vehicle = GivenVehicle();

        var deactivation = await Blocks.FindBlockingDeactivationAsync(School, vehicle.VehicleId, default);

        Assert.That(deactivation, Is.Null);
    }

    [Test]
    public void Vehicle_without_a_creation_record_cannot_be_assumed_never_bookable()
    {
        var imported = TestData.Vehicle(School, Branch);

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Blocks.FindBlockingDeactivationAsync(School, imported.VehicleId, default)
        );

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.VehicleOriginNotVerified));
    }

    [Test]
    public async Task Last_completed_deactivation_with_a_block_is_the_blocking_one()
    {
        var vehicle = TestData.Vehicle(School, Branch);
        var last = GivenDeactivatedBefore(vehicle);

        var deactivation = await Blocks.FindBlockingDeactivationAsync(School, vehicle.VehicleId, default);

        Assert.That(deactivation, Is.SameAs(last));
        // A vehicle with a state change needs no creation record: the change itself is its history.
        Operations.Verify(
            x => x.HasCreationRecordAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Test]
    public void Last_completed_change_that_is_a_reactivation_leaves_the_block_unverified()
    {
        var vehicle = GivenVehicle();
        GivenLastCompleted(
            vehicle,
            TestData.StateChange(
                vehicle,
                StateChangeType.Reactivate,
                SagaStatus.Completed,
                Admin,
                Start,
                blockId: Guid.NewGuid(),
                blockOperationId: Guid.NewGuid()
            )
        );

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Blocks.FindBlockingDeactivationAsync(School, vehicle.VehicleId, default)
        );

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.BlockNotVerified));
    }

    [Test]
    public void Last_completed_deactivation_without_a_block_leaves_the_block_unverified()
    {
        var vehicle = GivenVehicle();
        GivenLastCompleted(
            vehicle,
            TestData.StateChange(vehicle, StateChangeType.Deactivate, SagaStatus.Completed, Admin, Start)
        );

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Blocks.FindBlockingDeactivationAsync(School, vehicle.VehicleId, default)
        );

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.BlockNotVerified));
    }

    [Test]
    public void Active_block_of_the_same_operation_vehicle_and_identifier_is_accepted()
    {
        var (operationId, vehicleId, blockId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        GivenBlock(operationId, vehicleId, blockId);

        Assert.DoesNotThrowAsync(() =>
            Blocks.RequireActiveBlockAsync(School, vehicleId, operationId, blockId, default)
        );

        Scheduling.Verify(x => x.FindOutcomeAsync(School, operationId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase("unknown to Scheduling")]
    [TestCase("released")]
    [TestCase("rejected")]
    [TestCase("other operation")]
    [TestCase("other vehicle")]
    [TestCase("other block")]
    [TestCase("no block")]
    public void Block_that_is_not_the_active_block_of_the_operation_is_refused(string wrong)
    {
        var (operationId, vehicleId, blockId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var valid = new BlockResult(operationId, vehicleId, BlockStatuses.Active, blockId, null);
        BlockResult? outcome = wrong switch
        {
            "unknown to Scheduling" => null,
            "released" => valid with { Status = BlockStatuses.Released },
            "rejected" => valid with { Status = BlockStatuses.Rejected },
            "other operation" => valid with { OperationId = Guid.NewGuid() },
            "other vehicle" => valid with { VehicleId = Guid.NewGuid() },
            "other block" => valid with { BlockId = Guid.NewGuid() },
            _ => valid with { BlockId = null },
        };
        Scheduling
            .Setup(x => x.FindOutcomeAsync(School, operationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(outcome);

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Blocks.RequireActiveBlockAsync(School, vehicleId, operationId, blockId, default)
        );

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.BlockNotVerified));
    }

    [Test]
    public void Block_of_another_school_is_not_found_and_is_refused()
    {
        var (operationId, vehicleId, blockId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        GivenBlock(operationId, vehicleId, blockId);

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Blocks.RequireActiveBlockAsync(Guid.NewGuid(), vehicleId, operationId, blockId, default)
        );
    }
}
