namespace Vairas.VehicleManagement.Integrations;

public sealed class UserProfilesClient(IDependencyTransport transport, IOptions<DependencyOptions> optionsSettings)
    : IUserProfileClient
{
    private readonly DependencyOptions options = optionsSettings.Value;

    public async Task RequireActiveAsync(Guid userId, CancellationToken ct)
    {
        var result = await transport.SendAsync<Status>(
            options.UserManagementBaseUrl,
            $"internal/v1/users/{userId:D}/status",
            null,
            ct
        );
        if (result.UserId != userId)
        {
            throw new ServiceUnavailableException();
        }

        if (!result.Active)
        {
            throw new ForbiddenException();
        }
    }

    public Task<ProfileBinding> GetTeacherBindingAsync(Guid teacherId, CancellationToken ct) =>
        transport.SendAsync<ProfileBinding>(
            options.UserManagementBaseUrl,
            $"internal/v1/profiles/teacher/{teacherId:D}",
            null,
            ct
        );

    private sealed record Status(Guid UserId, bool Active);
}
