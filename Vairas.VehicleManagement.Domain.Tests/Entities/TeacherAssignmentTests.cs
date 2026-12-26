namespace Vairas.VehicleManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class TeacherAssignmentTests
{
    [Test]
    public void Rebinding_moves_the_assignment_to_the_new_membership_and_restarts_its_date()
    {
        var assigned = new DateTimeOffset(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);
        var assignment = new TeacherAssignment
        {
            VehicleId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            TeacherId = Guid.NewGuid(),
            SchoolMembershipId = Guid.NewGuid(),
            AssignedAt = assigned,
        };
        var (teacher, membership) = (assignment.TeacherId, Guid.NewGuid());

        assignment.Rebind(membership, assigned.AddDays(3));

        Assert.Multiple(() =>
        {
            Assert.That(assignment.SchoolMembershipId, Is.EqualTo(membership));
            Assert.That(assignment.AssignedAt, Is.EqualTo(assigned.AddDays(3)));
            Assert.That(assignment.TeacherId, Is.EqualTo(teacher));
        });
    }
}
