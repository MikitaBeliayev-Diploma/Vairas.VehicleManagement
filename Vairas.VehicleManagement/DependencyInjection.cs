namespace Vairas.VehicleManagement;

public static class DependencyInjection
{
    /// <summary>
    /// Registers everything that belongs to the HTTP host: options, serialization, error handling, the OpenAPI
    /// document, the category catalogue, outgoing HTTP clients, the message broker, authentication and
    /// authorization, health checks and telemetry. Each concern keeps its own *Configuration class in
    /// <c>Configuration/</c>.
    /// </summary>
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        return services
            .AddVehicleOptions(configuration)
            .AddStrictJsonSerialization()
            .AddExceptionHandling()
            .AddOpenApiDocument()
            .AddCategoryCatalogue()
            .AddDependencyHttpClients()
            .AddMessageBroker()
            .AddBearerAuthentication()
            .AddEntryAuthorization()
            .AddServiceHealthChecks()
            .AddServiceTelemetry(configuration);
    }
}
