namespace Vairas.VehicleManagement.Middleware;

/// <summary>
/// Limits a request made on behalf of a user by the assistant to the read operations the shared ReadPreviewV1 policy
/// allows for this service: only the vehicle list of the school (get_school_resources). Runs after authentication,
/// because the policy reads the token, and before authorization.
/// </summary>
public sealed class ReadPreviewDelegationMiddleware(RequestDelegate next)
{
    /// <summary>The name under which the shared policy knows this service.</summary>
    private const string ServiceName = "vehicle-management";

    public Task InvokeAsync(HttpContext http)
    {
        return ReadPreviewDelegation.EnforceAsync(http, next, ServiceName);
    }
}
