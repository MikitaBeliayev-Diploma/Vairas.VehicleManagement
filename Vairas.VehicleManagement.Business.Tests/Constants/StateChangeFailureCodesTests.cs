namespace Vairas.VehicleManagement.Business.Tests.Constants;

[TestFixture, Category("Unit")]
public sealed class StateChangeFailureCodesTests
{
    // The codes are stored with the operation and returned to clients: their text must not change.
    [Test]
    public void Every_expected_error_has_its_own_code()
    {
        Assert.Multiple(() =>
        {
            Assert.That(StateChangeFailureCodes.From(new BadRequestException()), Is.EqualTo("VALIDATION_FAILED"));
            Assert.That(
                StateChangeFailureCodes.From(new UnauthorizedException()),
                Is.EqualTo("AUTHENTICATION_REQUIRED")
            );
            Assert.That(StateChangeFailureCodes.From(new ForbiddenException()), Is.EqualTo("ACCESS_DENIED"));
            Assert.That(StateChangeFailureCodes.From(new NotFoundException()), Is.EqualTo("NOT_FOUND"));
            Assert.That(StateChangeFailureCodes.From(new ConflictException()), Is.EqualTo("RESOURCE_CONFLICT"));
            Assert.That(
                StateChangeFailureCodes.From(new UnprocessableEntityException()),
                Is.EqualTo("BUSINESS_RULE_REJECTED")
            );
            Assert.That(
                StateChangeFailureCodes.From(new ServiceUnavailableException()),
                Is.EqualTo("DEPENDENCY_UNAVAILABLE")
            );
        });
    }

    [Test]
    public void Anything_else_is_treated_as_a_dependency_that_did_not_answer()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                StateChangeFailureCodes.From(new InvalidOperationException()),
                Is.EqualTo(StateChangeFailureCodes.DependencyUnavailable)
            );
            Assert.That(
                StateChangeFailureCodes.From(new TimeoutException()),
                Is.EqualTo(StateChangeFailureCodes.DependencyUnavailable)
            );
        });
    }

    [Test]
    public void Refusal_of_Scheduling_without_a_code_has_its_own_code()
    {
        Assert.That(StateChangeFailureCodes.SchedulingConflict, Is.EqualTo("SCHEDULING_CONFLICT"));
    }
}
