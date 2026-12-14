namespace Vairas.VehicleManagement.Configuration;

public static class ConfigureHttpClients
{
    public static IServiceCollection AddDependencyHttpClients(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<DependencyCorrelationHandler>();
        services
            .AddHttpClient("dependencies", client => client.Timeout = TimeSpan.FromSeconds(5))
            .AddHttpMessageHandler<DependencyCorrelationHandler>();
        services.AddSingleton<IWorkloadTokens, WorkloadTokens>();
        services.AddScoped<IDependencyTransport, DependencyTransport>();
        services.AddScoped<ISchoolAuthorityClient, SchoolAuthorityClient>();
        services.AddScoped<IUserProfileClient, UserProfilesClient>();
        services.AddScoped<IVehicleActorFactory, VehicleActorFactory>();
        services.AddScoped<ISchedulingBlockClient, SchedulingGate>();
        return services;
    }
}
