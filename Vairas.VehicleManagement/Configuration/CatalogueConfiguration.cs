namespace Vairas.VehicleManagement.Configuration;

public static class CatalogueConfiguration
{
    /// <summary>The catalogue file is read once, so one instance serves the whole process.</summary>
    public static IServiceCollection AddCategoryCatalogue(this IServiceCollection services)
    {
        services.AddSingleton<ICategoryCatalogue, CategoryCatalogue>();
        return services;
    }
}
