namespace Vairas.VehicleManagement.Persistence.DataAccess;

public sealed class VehicleDbContext(DbContextOptions<VehicleDbContext> options) : DbContext(options)
{
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<VehicleCategory> VehicleCategories => Set<VehicleCategory>();
    public DbSet<TeacherAssignment> TeacherAssignments => Set<TeacherAssignment>();
    public DbSet<Maintenance> Maintenances => Set<Maintenance>();
    public DbSet<VehicleOperation> VehicleOperations => Set<VehicleOperation>();
    public DbSet<CommandRequest> CommandRequests => Set<CommandRequest>();
    public DbSet<StateChangeOperation> StateChangeOperations => Set<StateChangeOperation>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VehicleDbContext).Assembly);

        // Columns are the snake_case form of the property names; tables are named in the entity configurations.
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            property.SetColumnName(NpgsqlSnakeCaseNameTranslator.ConvertToSnakeCase(property.Name));
        }
    }
}
