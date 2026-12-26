namespace Vairas.VehicleManagement.Business.Requests;

/// <summary>Asks School Management whether an actor or a teacher may act in a school and a branch.</summary>
public sealed record VehicleAuthorityRequest(
    Guid SchoolId,
    Guid? BranchId = null,
    Guid? ActorUserId = null,
    Guid? TeacherId = null,
    Guid? SchoolMembershipId = null
);
