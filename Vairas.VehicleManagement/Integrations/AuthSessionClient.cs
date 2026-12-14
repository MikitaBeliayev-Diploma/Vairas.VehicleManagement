namespace Vairas.VehicleManagement.Integrations;

public sealed class AuthSessionClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    IOptions<DependencyOptions> options,
    TimeProvider clock
) : DependencyClient(http, tokens)
{
    /// <summary>
    /// Asks Authentication whether the session of a signed token is still open. Returns the moment until which the
    /// answer may be relied on.
    /// </summary>
    public async Task<DateTimeOffset> ValidateAsync(Guid identityId, Guid sessionId, CancellationToken ct)
    {
        var session = await PostAsync<SessionValidationResult>(
            options.Value.AuthBaseUrl,
            IntegrationConstants.SessionValidationPath,
            new { identityId, sessionId },
            ct
        );
        // An answer about another session, or one that has already expired, cannot be trusted at all.
        if (
            session.IdentityId != identityId
            || session.SessionId != sessionId
            || session.ValidUntil <= clock.GetUtcNow()
        )
        {
            throw new ServiceUnavailableException();
        }

        if (!session.Active)
        {
            throw new UnauthorizedException(ErrorMessages.SessionInvalid);
        }

        return session.ValidUntil;
    }
}
