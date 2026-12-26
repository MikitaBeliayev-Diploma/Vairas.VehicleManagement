namespace Vairas.VehicleManagement.Business.Dtos;

public sealed record TeacherAssignmentDto(Guid TeacherId, Guid SchoolMembershipId, DateTimeOffset AssignedAt);
