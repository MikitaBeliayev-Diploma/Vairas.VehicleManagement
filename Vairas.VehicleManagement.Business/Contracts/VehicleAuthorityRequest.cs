namespace Vairas.VehicleManagement.Business.Contracts;

/// <summary>Read-only exact school/branch/actor/teacher authority query.</summary>
public sealed record VehicleAuthorityRequest(
    Guid SchoolId,
    Guid? BranchId = null,
    Guid? ActorUserId = null,
    Guid? TeacherId = null,
    Guid? SchoolMembershipId = null
);
