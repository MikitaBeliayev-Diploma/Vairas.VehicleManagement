namespace Vairas.VehicleManagement.Business.Interfaces;

/// <summary>Checks who may act on the vehicles of a school.</summary>
public interface IVehicleAuthorizationService
{
    /// <summary>
    /// Confirms that the actor is an active administrator of the school (and of the branch, when given). Returns
    /// the actor trusted no longer than the confirmation is valid.
    /// </summary>
    Task<VehicleActor> AuthorizeAdministratorAsync(
        Guid schoolId,
        Guid? branchId,
        VehicleActor actor,
        CancellationToken ct
    );

    /// <summary>
    /// Confirms, without a session, that a user is still an active administrator of the school and the branch. Used
    /// when a stored request is carried out later. Returns the moment until which the confirmation is valid.
    /// </summary>
    Task<DateTimeOffset> ConfirmAdministratorAsync(Guid schoolId, Guid branchId, Guid userId, CancellationToken ct);

    /// <summary>Confirms that an active teacher of the branch may be assigned and under which membership.</summary>
    Task<TeacherAuthority> AuthorizeTeacherAsync(
        Guid schoolId,
        Guid branchId,
        Guid actorUserId,
        Guid teacherId,
        CancellationToken ct
    );

    /// <summary>
    /// Checks for another service whether the branch of a vehicle, and the teacher assigned to it, are still in
    /// good standing. A refusal is an answer here, not an error: the vehicle is then simply not eligible.
    /// </summary>
    Task<SourceVerification> VerifySourceAsync(
        Guid schoolId,
        Guid branchId,
        TeacherAssignment? assignment,
        CancellationToken ct
    );

    /// <summary>
    /// Checks the answer of School Management against the request. Returns the moment until which the answer may
    /// be relied on.
    /// </summary>
    DateTimeOffset RequireAuthority(VehicleAuthorityRequest request, VehicleAuthorityResult result);

    /// <summary>Throws <see cref="UnauthorizedException"/> when the session is no longer valid at the given moment.</summary>
    void RequireValidSession(VehicleActor actor, DateTimeOffset now);
}
