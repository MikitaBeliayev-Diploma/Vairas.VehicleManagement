namespace Vairas.VehicleManagement.Configuration;

public static class MessageBrokerConfiguration
{
    public static IServiceCollection AddMessageBroker(this IServiceCollection services)
    {
        services.AddSingleton<IEventPublisher, ServiceBusEventPublisher>();
        services.AddHostedService<WorkQueueWorker>();
        return services;
    }
}
