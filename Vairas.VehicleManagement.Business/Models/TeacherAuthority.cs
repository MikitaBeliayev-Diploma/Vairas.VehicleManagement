namespace Vairas.VehicleManagement.Business.Models;

/// <summary>The school membership a teacher is assigned under and the moment until which it was confirmed.</summary>
public sealed record TeacherAuthority(Guid SchoolMembershipId, DateTimeOffset ValidUntil);
