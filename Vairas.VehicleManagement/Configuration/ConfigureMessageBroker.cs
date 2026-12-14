namespace Vairas.VehicleManagement.Configuration;

public static class ConfigureMessageBroker
{
    public static IServiceCollection AddMessageBroker(this IServiceCollection services)
    {
        services.AddSingleton<IEventPublisher, ServiceBusPublisher>();
        services.AddHostedService<BackgroundWorkers>();
        return services;
    }
}
