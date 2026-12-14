namespace Vairas.VehicleManagement.Controllers.Vehicles.Requests;

/// <summary>Replace teacher assignments; the server resolves exact current memberships.</summary>
public sealed record ReplaceTeacherAssignmentsRequest(long ExpectedRevision, Guid[] TeacherIds);
