namespace Vairas.VehicleManagement.Persistence.EntityTypeConfigurations;

public sealed class MaintenanceEntityTypeConfiguration : IEntityTypeConfiguration<Maintenance>
{
    public void Configure(EntityTypeBuilder<Maintenance> builder)
    {
        builder.ToTable(MaintenanceMetadata.TableName);
        builder.HasKey(x => x.MaintenanceId);
        builder.HasAlternateKey(x => new
        {
            x.MaintenanceId,
            x.VehicleId,
            x.SchoolId,
        });
        builder.HasIndex(x => new
        {
            x.SchoolId,
            x.VehicleId,
            x.Status,
        });
        // A vehicle has at most one maintenance in progress.
        builder.HasIndex(x => new { x.VehicleId, x.SchoolId }).IsUnique().HasFilter("status = 'InProgress'");
        builder.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(1L);
        builder.Property(x => x.Type).HasConversion<string>();
        builder.Property(x => x.Status).HasConversion<string>().HasDefaultValue(MaintenanceStatus.Scheduled);
        builder
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(x => new { x.VehicleId, x.SchoolId })
            .HasPrincipalKey(x => new { x.VehicleId, x.SchoolId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
