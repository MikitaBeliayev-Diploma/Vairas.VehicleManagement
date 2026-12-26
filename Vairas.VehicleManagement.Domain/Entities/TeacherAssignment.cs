namespace Vairas.VehicleManagement.Domain.Entities;

public sealed class TeacherAssignment
{
    public required Guid VehicleId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid TeacherId { get; init; }
    public required Guid SchoolMembershipId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }

    /// <summary>Binds the assignment to the membership the teacher has now, after the teacher left and rejoined.</summary>
    public void Rebind(Guid schoolMembershipId, DateTimeOffset reboundAt)
    {
        SchoolMembershipId = schoolMembershipId;
        AssignedAt = reboundAt;
    }
}
