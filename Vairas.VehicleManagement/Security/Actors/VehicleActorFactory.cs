namespace Vairas.VehicleManagement.Security.Actors;

public sealed class VehicleActorFactory(
    IDependencyTransport transport,
    IOptions<DependencyOptions> optionsSettings,
    IVehicleAuthorizationService authorization,
    TimeProvider clock
) : IVehicleActorFactory
{
    private readonly DependencyOptions options = optionsSettings.Value;

    public async Task<VehicleActor> CreateAsync(HttpContext http, CancellationToken ct)
    {
        var authenticated = await http.AuthenticateAsync("User");
        if (
            !authenticated.Succeeded
            || authenticated.Principal is not ClaimsPrincipal user
            || !Guid.TryParse(user.FindFirstValue("sub"), out var identity)
            || identity == Guid.Empty
            || !Guid.TryParse(user.FindFirstValue("sid"), out var sid)
            || sid == Guid.Empty
        )
        {
            throw new UnauthorizedException(ErrorMessages.InvalidIdentity);
        }

        var started = clock.GetUtcNow();
        var session = await transport.SendAsync<Session>(
            options.AuthBaseUrl,
            "internal/v1/sessions/validate",
            new { identityId = identity, sessionId = sid },
            ct
        );
        if (session.IdentityId != identity || session.SessionId != sid || session.ValidUntil <= clock.GetUtcNow())
        {
            throw new ServiceUnavailableException();
        }

        if (!session.Active)
        {
            throw new UnauthorizedException(ErrorMessages.SessionInvalid);
        }

        var raw = http.Request.Headers.Authorization.ToString();
        if (!raw.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedException(ErrorMessages.InvalidIdentity);
        }
        // A token delegated to the assistant is bound to another audience, so the profile is resolved by identity and session.
        var profile = Vairas.VehicleManagement.Security.Delegation.ReadPreviewDelegation.Marked(user)
            ? await transport.SendAsync<SelfProfile>(
                options.UserManagementBaseUrl,
                "internal/v1/profiles/assistant-actor",
                new { identityId = identity, sessionId = sid },
                ct
            )
            : await transport.SendAsync<SelfProfile>(
                options.UserManagementBaseUrl,
                "api/v1/users/me",
                null,
                ct,
                raw[7..]
            );
        if (profile.UserId == Guid.Empty || profile.Status != "Active")
        {
            throw new ForbiddenException();
        }

        var actor = new VehicleActor(
            profile.UserId,
            session.ValidUntil < started.AddSeconds(30) ? session.ValidUntil : started.AddSeconds(30)
        );
        authorization.RequireValidSession(actor, clock.GetUtcNow());
        return actor;
    }

    private sealed record Session(bool Active, Guid IdentityId, Guid SessionId, DateTimeOffset ValidUntil);

    private sealed record SelfProfile(Guid UserId, string Status);
}
