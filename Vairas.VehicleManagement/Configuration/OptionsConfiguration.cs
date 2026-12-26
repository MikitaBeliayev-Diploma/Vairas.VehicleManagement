namespace Vairas.VehicleManagement.Configuration;

/// <summary>Binds and validates every strongly typed options section; invalid required settings fail at startup.</summary>
public static class OptionsConfiguration
{
    public static IServiceCollection AddVehicleOptions(this IServiceCollection services, IConfiguration configuration)
    {
        AddValidated<JwtOptions, JwtOptionsValidator>(
            services,
            configuration.GetSection(ConfigurationConstants.AuthenticationSection)
        );
        AddValidated<DependencyOptions, DependencyOptionsValidator>(
            services,
            configuration.GetSection(ConfigurationConstants.DependenciesSection)
        );
        AddValidated<CatalogueOptions, CatalogueOptionsValidator>(
            services,
            configuration.GetSection(ConfigurationConstants.CatalogueSection)
        );
        services
            .AddOptions<SchedulingOptions>()
            .Bind(configuration.GetSection(ConfigurationConstants.SchedulingSection));
        services.AddOptions<WorkerOptions>().Bind(configuration.GetSection(ConfigurationConstants.WorkersSection));
        services.AddOptions<HostFilteringOptions>().ValidateOnStart();
        services.AddSingleton<IValidateOptions<HostFilteringOptions>, AllowedHostsValidator>();
        return services;
    }

    private static void AddValidated<TOptions, TValidator>(IServiceCollection services, IConfigurationSection section)
        where TOptions : class
        where TValidator : class, IValidateOptions<TOptions>
    {
        services.AddOptions<TOptions>().Bind(section).ValidateOnStart();
        services.AddSingleton<IValidateOptions<TOptions>, TValidator>();
    }
}
