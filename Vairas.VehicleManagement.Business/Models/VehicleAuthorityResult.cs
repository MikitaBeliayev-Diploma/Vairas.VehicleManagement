namespace Vairas.VehicleManagement.Business.Models;

/// <summary>The answer of School Management; the identifiers repeat the request it answers.</summary>
public sealed record VehicleAuthorityResult(
    bool Allowed,
    Guid SchoolId,
    Guid? BranchId,
    Guid? ActorUserId,
    Guid? TeacherId,
    Guid? SchoolMembershipId,
    Guid? TeacherUserId,
    long SchoolRevision,
    long? BranchRevision,
    long? MembershipRevision,
    DateTimeOffset ValidUntil
);
