namespace Vairas.VehicleManagement.Business.Tests.Services;

/// <summary>What the processor stores when a step fails: whether it is repeated, with which code and when.</summary>
[TestFixture, Category("Unit")]
public sealed class StateChangeProcessorFailureTests : StateChangeProcessorTestBase
{
    // The delay doubles with every attempt up to two to the eighth; up to four seconds are added at random.
    [TestCase(0, 2)]
    [TestCase(1, 4)]
    [TestCase(3, 16)]
    [TestCase(7, 256)]
    [TestCase(8, 256)]
    [TestCase(40, 256)]
    public async Task Retry_is_delayed_longer_with_every_attempt_up_to_a_limit(int earlierAttempts, int delaySeconds)
    {
        var operation = GivenDeactivation(
            GivenVehicle(VehicleStatus.Active),
            SagaStatus.Blocking,
            attempts: earlierAttempts
        );
        GivenSchedulingFails(operation, new ServiceUnavailableException());

        await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Attempts, Is.EqualTo(earlierAttempts + 1));
            Assert.That(
                (operation.NextAttemptAt - DatabaseNow).TotalSeconds,
                Is.GreaterThanOrEqualTo(delaySeconds).And.LessThan(delaySeconds + 5)
            );
        });
    }

    [Test]
    public async Task Failed_step_gives_the_operation_back_so_another_worker_can_retry_it()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Blocking);
        GivenSchedulingFails(operation, new ServiceUnavailableException());

        var processed = await Process(operation);

        Assert.That(processed, Is.True);
        AssertLeftForRecovery(operation, SagaStatus.Blocking, StateChangeFailureCodes.DependencyUnavailable);
        // The claim and the record of the failure.
        VerifyCommitted(Times.Exactly(2));
    }

    [Test]
    public async Task Failure_that_is_not_an_expected_error_is_recorded_as_an_unavailable_dependency()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Blocking);
        GivenSchedulingFails(operation, new InvalidOperationException("Connection reset"));

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.Blocking, StateChangeFailureCodes.DependencyUnavailable);
    }

    // Only the step that changes the vehicle may end an operation for good; before it nothing was decided yet.
    [Test]
    public async Task Refusal_outside_the_step_that_changes_the_vehicle_is_retried()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Blocking);
        GivenSchedulingFails(operation, new ForbiddenException());

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.Blocking, StateChangeFailureCodes.AccessDenied);
    }

    [Test]
    public async Task Broken_rule_outside_the_step_that_changes_the_vehicle_is_retried()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Blocking);
        GivenSchedulingFails(operation, new UnprocessableEntityException());

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.Blocking, StateChangeFailureCodes.BusinessRuleRejected);
    }

    [Test]
    public async Task Failure_of_a_retried_step_replaces_the_earlier_error_code()
    {
        var operation = GivenDeactivation(
            GivenVehicle(VehicleStatus.Active),
            SagaStatus.NeedsRecovery,
            resumeStatus: SagaStatus.Blocking,
            errorCode: StateChangeFailureCodes.DependencyUnavailable,
            attempts: 2
        );
        GivenSchedulingFails(operation, new NotFoundException());

        await Process(operation);

        AssertLeftForRecovery(operation, SagaStatus.Blocking, StateChangeFailureCodes.NotFound);
    }

    [Test]
    public async Task Failure_is_not_recorded_when_another_worker_took_the_operation_over()
    {
        var operation = GivenDeactivation(GivenVehicle(VehicleStatus.Active), SagaStatus.Blocking);
        GivenSchedulingFails(operation, new ServiceUnavailableException());
        GivenLeaseLostAfterTheClaim(operation);

        var processed = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(processed, Is.True);
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Blocking));
            Assert.That(operation.ErrorCode, Is.Null);
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Refused_reactivation_is_final_and_is_never_claimed_again()
    {
        var vehicle = GivenVehicle();
        var operation = GivenReactivation(vehicle, SagaStatus.ApplyingVehicleState);
        GivenInactiveUser(Admin);
        await Process(operation);
        Advance(TimeSpan.FromSeconds(310));

        var again = await Process(operation);

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.False);
            Assert.That(operation.Status, Is.EqualTo(SagaStatus.Rejected));
            Assert.That(operation.Attempts, Is.EqualTo(1));
        });
    }

    private void GivenSchedulingFails(StateChangeOperation operation, Exception failure)
    {
        Scheduling
            .Setup(x => x.FindOutcomeAsync(School, operation.OperationId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
    }
}
