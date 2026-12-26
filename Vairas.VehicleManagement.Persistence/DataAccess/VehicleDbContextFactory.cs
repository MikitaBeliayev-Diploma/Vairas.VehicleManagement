namespace Vairas.VehicleManagement.Persistence.DataAccess;

public sealed class VehicleDbContextFactory : IDesignTimeDbContextFactory<VehicleDbContext>
{
    public VehicleDbContext CreateDbContext(string[] args)
    {
        return new(
            new DbContextOptionsBuilder<VehicleDbContext>()
                .UseNpgsql(
                    Environment.GetEnvironmentVariable("VAIRAS_MIGRATION_CONNECTION")
                        ?? "Host=localhost;Database=vairas_vehicle_management;Username=v_vehicle_management_migration"
                )
                .Options
        );
    }
}
