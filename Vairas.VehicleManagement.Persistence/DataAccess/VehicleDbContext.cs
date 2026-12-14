namespace Vairas.VehicleManagement.Persistence.DataAccess;

public sealed class VehicleDbContext(DbContextOptions<VehicleDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder b) => VehicleModel.Configure(b);
}
