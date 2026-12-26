namespace Vairas.VehicleManagement.Integrations;

public sealed class UserProfileClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    IOptions<DependencyOptions> options
) : DependencyClient(http, tokens), IUserProfileClient
{
    public async Task RequireActiveAsync(Guid userId, CancellationToken ct)
    {
        var result = await GetAsync<UserStatusResponse>(
            options.Value.UserManagementBaseUrl,
            string.Format(CultureInfo.InvariantCulture, IntegrationConstants.UserStatusPathFormat, userId),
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

    public Task<ProfileBinding> GetTeacherBindingAsync(Guid teacherId, CancellationToken ct)
    {
        return GetAsync<ProfileBinding>(
            options.Value.UserManagementBaseUrl,
            string.Format(CultureInfo.InvariantCulture, IntegrationConstants.TeacherBindingPathFormat, teacherId),
            ct
        );
    }
}
