namespace Vairas.VehicleManagement.Tests;

public sealed class TestUsers : IUserProfileClient
{
    public HashSet<Guid> Inactive { get; } = [];
    public bool BrokenBinding { get; set; }

    public Task RequireActiveAsync(Guid userId, CancellationToken ct)
    {
        if (Inactive.Contains(userId))
        {
            throw new ForbiddenException();
        }

        return Task.CompletedTask;
    }

    public Task<ProfileBinding> GetTeacherBindingAsync(Guid teacherId, CancellationToken ct) =>
        Task.FromResult(
            new ProfileBinding(
                "Teacher",
                teacherId,
                BrokenBinding ? Guid.NewGuid() : teacherId,
                !Inactive.Contains(teacherId)
            )
        );
}
