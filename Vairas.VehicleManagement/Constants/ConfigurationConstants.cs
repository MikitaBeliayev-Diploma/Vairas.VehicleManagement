namespace Vairas.VehicleManagement.Constants;

/// <summary>Names of configuration sections and keys read by the host.</summary>
public static class ConfigurationConstants
{
    public const string ConnectionStringName = "VehicleManagement";

    public const string AuthenticationSection = "Authentication";
    public const string DependenciesSection = "Dependencies";
    public const string CatalogueSection = "Catalogue";
    public const string SchedulingSection = "Scheduling";
    public const string WorkersSection = "Workers";

    public const string AllowedHostsKey = "AllowedHosts";
    public const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>The environment of the integration tests. Like Development, it may use local-only settings.</summary>
    public const string TestingEnvironment = "Testing";
}
