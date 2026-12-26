namespace Vairas.VehicleManagement.Constants;

/// <summary>Names of the authorization policies. A workload policy is named after the token scope it requires.</summary>
public static class AuthorizationPolicies
{
    /// <summary>A signed-in user calling through the gateway.</summary>
    public const string VehicleEntry = "VehicleEntry";

    public const string EligibilityRead = "vehicles.eligibility.read";

    public static readonly IReadOnlyList<string> WorkloadScopes = [EligibilityRead];
}
