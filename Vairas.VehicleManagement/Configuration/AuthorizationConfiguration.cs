namespace Vairas.VehicleManagement.Configuration;

public static class AuthorizationConfiguration
{
    public static IServiceCollection AddEntryAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthorizationPolicies.VehicleEntry, policy =>
                policy.AddRequirements(new VehicleEntryRequirement())
            );
            foreach (var scope in AuthorizationPolicies.WorkloadScopes)
            {
                options.AddPolicy(scope, policy => policy.AddRequirements(new VehicleEntryRequirement(scope)));
            }
        });
        services.AddScoped<IAuthorizationHandler, VehicleEntryAuthorizationHandler>();
        services.AddScoped<IVehicleActorFactory, VehicleActorFactory>();
        return services;
    }
}
