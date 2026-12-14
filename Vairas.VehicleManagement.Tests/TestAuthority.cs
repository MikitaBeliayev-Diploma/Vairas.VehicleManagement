namespace Vairas.VehicleManagement.Tests;

public sealed class TestAuthority(FixedClock clock) : ISchoolAuthorityClient
{
    public bool Allowed { get; set; } = true;
    public bool Expired { get; set; }
    public Dictionary<Guid, Guid> Memberships { get; } = [];
    public Func<VehicleAuthorityRequest, VehicleAuthorityResult, VehicleAuthorityResult>? Alter { get; set; }

    public Task<VehicleAuthorityResult> ValidateAsync(VehicleAuthorityRequest request, CancellationToken ct)
    {
        Guid? membership = request.TeacherId is Guid teacher ? Memberships.GetValueOrDefault(teacher, teacher) : null;
        var result = new VehicleAuthorityResult(
            Allowed && (!request.SchoolMembershipId.HasValue || request.SchoolMembershipId == membership),
            request.SchoolId,
            request.BranchId,
            request.ActorUserId,
            request.TeacherId,
            membership,
            request.TeacherId,
            1,
            request.BranchId.HasValue ? 1 : null,
            membership.HasValue ? 1 : null,
            Expired ? clock.Now.AddSeconds(-1) : clock.Now.AddSeconds(30)
        );
        return Task.FromResult(Alter?.Invoke(request, result) ?? result);
    }
}
