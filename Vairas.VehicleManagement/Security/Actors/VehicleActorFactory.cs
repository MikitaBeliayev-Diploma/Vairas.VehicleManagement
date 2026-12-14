namespace Vairas.VehicleManagement.Security.Actors;

public sealed class VehicleActorFactory(
    AuthSessionClient sessions,
    SelfProfileClient profiles,
    IVehicleAuthorizationService authorization,
    TimeProvider clock
) : IVehicleActorFactory
{
    /// <summary>
    /// Turns the signed token of a request into the acting user. The order of the checks decides which error the
    /// caller sees: the token, then the session, then the bearer header, then the profile.
    /// </summary>
    public async Task<VehicleActor> CreateAsync(HttpContext http, CancellationToken ct)
    {
        var authenticated = await http.AuthenticateAsync(SecurityConstants.UserScheme);
        if (
            !authenticated.Succeeded
            || authenticated.Principal is not ClaimsPrincipal user
            || !Guid.TryParse(user.FindFirstValue(SecurityConstants.SubjectClaim), out var identityId)
            || identityId == Guid.Empty
            || !Guid.TryParse(user.FindFirstValue(SecurityConstants.SessionIdClaim), out var sessionId)
            || sessionId == Guid.Empty
        )
        {
            throw new UnauthorizedException(ErrorMessages.InvalidIdentity);
        }

        var started = clock.GetUtcNow();
        var sessionValidUntil = await sessions.ValidateAsync(identityId, sessionId, ct);

        var authorizationHeader = http.Request.Headers.Authorization.ToString();
        if (!authorizationHeader.StartsWith(SecurityConstants.BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedException(ErrorMessages.InvalidIdentity);
        }

        var userId = ReadPreviewDelegation.Marked(user)
            ? await profiles.GetAssistantActorUserIdAsync(identityId, sessionId, ct)
            : await profiles.GetUserIdAsync(authorizationHeader[SecurityConstants.BearerPrefix.Length..], ct);

        // The actor is trusted for 30 seconds from the start of the check, and never longer than the session.
        var trustedUntil = started.AddSeconds(30);
        var actor = new VehicleActor(userId, sessionValidUntil < trustedUntil ? sessionValidUntil : trustedUntil);
        authorization.RequireValidSession(actor, clock.GetUtcNow());
        return actor;
    }
}
