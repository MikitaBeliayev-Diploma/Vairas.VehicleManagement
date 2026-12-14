namespace Vairas.VehicleManagement.Business.Contracts;

/// <summary>One current vehicle teacher assignment and its exact authority basis.</summary>
public sealed record TeacherAssignmentResponse(Guid TeacherId, Guid SchoolMembershipId, DateTimeOffset AssignedAt);
