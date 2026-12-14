namespace Vairas.VehicleManagement.Constants;

/// <summary>Authentication scheme names and the token claims the service reads.</summary>
public static class SecurityConstants
{
    /// <summary>Chooses <see cref="UserScheme"/> or <see cref="WorkloadScheme"/> from the route.</summary>
    public const string EntryScheme = "Entry";
    public const string UserScheme = "User";
    public const string WorkloadScheme = "Workload";

    public const string BearerScheme = "Bearer";
    public const string BearerPrefix = "Bearer ";

    public const string SubjectClaim = "sub";
    public const string SessionIdClaim = "sid";
    public const string ScopeClaim = "scope";
}
