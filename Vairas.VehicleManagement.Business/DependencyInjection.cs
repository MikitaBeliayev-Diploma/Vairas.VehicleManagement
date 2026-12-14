namespace Vairas.VehicleManagement.Business;

public static class DependencyInjection
{
    /// <summary>Registers the business services and the clock.</summary>
    public static IServiceCollection AddBusiness(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IVehicleAuthorizationService, VehicleAuthorizationService>();
        services.AddScoped<IVehicleCommandJournal, VehicleCommandJournal>();
        services.AddScoped<IVehicleBlockVerifier, VehicleBlockVerifier>();
        services.AddScoped<IVehicleEditGuard, VehicleEditGuard>();
        services.AddScoped<IVehicleService, VehicleService>();
        services.AddScoped<IVehicleStateChangeService, VehicleStateChangeService>();
        services.AddScoped<IVehicleEligibilityService, VehicleEligibilityService>();
        services.AddScoped<IStateChangeProcessor, StateChangeProcessor>();
        services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
        return services;
    }
}
