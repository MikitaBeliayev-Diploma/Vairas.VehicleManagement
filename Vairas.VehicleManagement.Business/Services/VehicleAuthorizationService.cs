namespace Vairas.VehicleManagement.Business.Services;

public sealed class VehicleAuthorizationService(
    ISchoolAuthorityClient schoolAuthority,
    IUserProfileClient userProfiles,
    TimeProvider clock
) : IVehicleAuthorizationService
{
    public async Task<VehicleActor> AuthorizeAdministratorAsync(
        Guid schoolId,
        Guid? branchId,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        VehicleCommandValidator.RequireId(schoolId);
        RequireValidSession(actor, clock.GetUtcNow());
        return actor.LimitedTo(await ConfirmAsync(schoolId, branchId, actor.UserId, ct));
    }

    public Task<DateTimeOffset> ConfirmAdministratorAsync(
        Guid schoolId,
        Guid branchId,
        Guid userId,
        CancellationToken ct
    )
    {
        return ConfirmAsync(schoolId, branchId, userId, ct);
    }

    public async Task<TeacherAuthority> AuthorizeTeacherAsync(
        Guid schoolId,
        Guid branchId,
        Guid actorUserId,
        Guid teacherId,
        CancellationToken ct
    )
    {
        var binding = await userProfiles.GetTeacherBindingAsync(teacherId, ct);
        if (
            binding.Kind != ProfileKinds.Teacher
            || binding.ProfileId != teacherId
            || binding.UserId == Guid.Empty
            || !binding.Active
        )
        {
            throw new ForbiddenException();
        }

        await userProfiles.RequireActiveAsync(binding.UserId, ct);
        var request = new VehicleAuthorityRequest(schoolId, branchId, actorUserId, teacherId);
        var result = await schoolAuthority.ValidateAsync(request, ct);
        var validUntil = RequireAuthority(request, result);
        // The membership must belong to the same person the teacher profile belongs to.
        if (result.TeacherUserId != binding.UserId)
        {
            throw new ServiceUnavailableException();
        }

        return new(result.SchoolMembershipId!.Value, validUntil);
    }

    public async Task<SourceVerification> VerifySourceAsync(
        Guid schoolId,
        Guid branchId,
        TeacherAssignment? assignment,
        CancellationToken ct
    )
    {
        var request = new VehicleAuthorityRequest(
            schoolId,
            branchId,
            ActorUserId: null,
            assignment?.TeacherId,
            assignment?.SchoolMembershipId
        );
        var result = await schoolAuthority.ValidateAsync(request, ct);
        try
        {
            RequireAuthority(request, result);
        }
        catch (ForbiddenException)
        {
            return new(Allowed: false, result.ValidUntil);
        }

        if (assignment is null)
        {
            return new(Allowed: true, result.ValidUntil);
        }

        var binding = await userProfiles.GetTeacherBindingAsync(assignment.TeacherId, ct);
        if (
            binding.ProfileId != assignment.TeacherId
            || binding.Kind != ProfileKinds.Teacher
            || binding.UserId != result.TeacherUserId
        )
        {
            throw new ServiceUnavailableException();
        }

        return new(binding.Active && await IsActiveAsync(binding.UserId, ct), result.ValidUntil);
    }

    public DateTimeOffset RequireAuthority(VehicleAuthorityRequest request, VehicleAuthorityResult result)
    {
        // An answer that does not repeat the request, is expired or lacks a revision cannot be trusted at all.
        if (
            result.SchoolId != request.SchoolId
            || result.BranchId != request.BranchId
            || result.ActorUserId != request.ActorUserId
            || result.TeacherId != request.TeacherId
            || result.ValidUntil <= clock.GetUtcNow()
            || result.SchoolRevision < 1
            || request.BranchId.HasValue && result.BranchRevision is not > 0
            || request.SchoolMembershipId.HasValue
                && result.Allowed
                && result.SchoolMembershipId != request.SchoolMembershipId
        )
        {
            throw new ServiceUnavailableException();
        }

        if (!result.Allowed)
        {
            throw new ForbiddenException();
        }

        if (request.TeacherId.HasValue && !HasTeacherMembership(result))
        {
            throw new ServiceUnavailableException();
        }

        return result.ValidUntil;
    }

    public void RequireValidSession(VehicleActor actor, DateTimeOffset now)
    {
        VehicleCommandValidator.RequireId(actor.UserId);
        if (actor.ValidUntil <= now)
        {
            throw new UnauthorizedException(ErrorMessages.SessionInvalid);
        }
    }

    private async Task<DateTimeOffset> ConfirmAsync(Guid schoolId, Guid? branchId, Guid userId, CancellationToken ct)
    {
        await userProfiles.RequireActiveAsync(userId, ct);
        var request = new VehicleAuthorityRequest(schoolId, branchId, userId);
        return RequireAuthority(request, await schoolAuthority.ValidateAsync(request, ct));
    }

    private async Task<bool> IsActiveAsync(Guid userId, CancellationToken ct)
    {
        try
        {
            await userProfiles.RequireActiveAsync(userId, ct);
            return true;
        }
        catch (ForbiddenException)
        {
            return false;
        }
    }

    private static bool HasTeacherMembership(VehicleAuthorityResult result)
    {
        return result.SchoolMembershipId is not null
            && result.SchoolMembershipId != Guid.Empty
            && result.TeacherUserId is not null
            && result.TeacherUserId != Guid.Empty
            && result.MembershipRevision is > 0;
    }
}
