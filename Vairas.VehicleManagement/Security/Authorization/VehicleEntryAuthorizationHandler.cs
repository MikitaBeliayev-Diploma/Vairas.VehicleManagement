namespace Vairas.VehicleManagement.Security.Authorization;

public sealed class VehicleEntryAuthorizationHandler(IOptions<JwtOptions> settings)
    : AuthorizationHandler<VehicleEntryRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        VehicleEntryRequirement requirement
    )
    {
        if (context.Resource is not HttpContext http)
        {
            return;
        }

        if (!http.Request.Path.StartsWithSegments(ApiConstants.InternalRoutePrefix))
        {
            if ((await http.AuthenticateAsync(SecurityConstants.UserScheme)).Succeeded)
            {
                context.Succeed(requirement);
            }

            return;
        }

        var result = await http.AuthenticateAsync(SecurityConstants.WorkloadScheme);
        if (!result.Succeeded || result.Principal is null)
        {
            return;
        }

        var client = result.Principal.FindFirstValue(SecurityConstants.SubjectClaim);
        var required = requirement.Scope ?? AuthorizationPolicies.EligibilityRead;
        var scopes = result
            .Principal.FindAll(SecurityConstants.ScopeClaim)
            .SelectMany(x => x.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        // A workload is let in only when both its signed token and the local allowlist grant the scope.
        if (
            client is not null
            && settings.Value.WorkloadClients.TryGetValue(client, out var allowed)
            && allowed.Contains(required, StringComparer.Ordinal)
            && scopes.Contains(required, StringComparer.Ordinal)
        )
        {
            context.Succeed(requirement);
        }
    }
}
