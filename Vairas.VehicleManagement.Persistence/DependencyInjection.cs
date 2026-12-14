namespace Vairas.VehicleManagement.Persistence;

public static class DependencyInjection
{
    /// <summary>Registers the database context, the repositories and the unit of work.</summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<VehicleDbContext>(options => VehicleDatabase.Configure(options, connectionString));
        services.AddScoped<IVehicleRepository, VehicleRepository>();
        services.AddScoped<IStateChangeOperationRepository, StateChangeOperationRepository>();
        services.AddScoped<IVehicleOperationRepository, VehicleOperationRepository>();
        services.AddScoped<ICommandRequestRepository, CommandRequestRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddScoped<IWorkQueueRepository, WorkQueueRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        return services;
    }
}
