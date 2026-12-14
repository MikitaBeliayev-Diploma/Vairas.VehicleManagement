namespace Vairas.VehicleManagement.Integrations;

/// <summary>
/// Resolves the user a signed-in identity belongs to. The identity of a token is not the user: the user is known
/// only to User Management.
/// </summary>
public sealed class SelfProfileClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    IOptions<DependencyOptions> options
) : DependencyClient(http, tokens)
{
    /// <summary>
    /// The active user who owns the token. The token itself is passed on, because User Management returns the
    /// profile of whoever calls it.
    /// </summary>
    public async Task<Guid> GetUserIdAsync(string userToken, CancellationToken ct)
    {
        var profile = await GetAsync<SelfProfileResponse>(
            options.Value.UserManagementBaseUrl,
            IntegrationConstants.SelfProfilePath,
            ct,
            userToken
        );
        return RequireActive(profile);
    }

    /// <summary>
    /// The active user an assistant acts for. A token delegated to the assistant is bound to another audience, so
    /// the profile is resolved by identity and session.
    /// </summary>
    public async Task<Guid> GetAssistantActorUserIdAsync(Guid identityId, Guid sessionId, CancellationToken ct)
    {
        var profile = await PostAsync<SelfProfileResponse>(
            options.Value.UserManagementBaseUrl,
            IntegrationConstants.AssistantActorProfilePath,
            new { identityId, sessionId },
            ct
        );
        return RequireActive(profile);
    }

    private static Guid RequireActive(SelfProfileResponse profile)
    {
        if (profile.UserId == Guid.Empty || profile.Status != IntegrationConstants.ActiveUserStatus)
        {
            throw new ForbiddenException();
        }

        return profile.UserId;
    }
}
