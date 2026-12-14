namespace Vairas.VehicleManagement.Configuration;

/// <summary>Application services; infrastructure registrations live in the dedicated Configure* classes.</summary>
public static class ConfigureDependencyInjection
{
    public static IServiceCollection AddVehicleServices(this IServiceCollection services)
    {
        services.AddSingleton<ICategoryCatalogue, CategoryCatalogue>();
        return services;
    }
}
