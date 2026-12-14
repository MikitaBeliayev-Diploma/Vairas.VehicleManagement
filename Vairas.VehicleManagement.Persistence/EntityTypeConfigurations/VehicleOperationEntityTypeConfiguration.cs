namespace Vairas.VehicleManagement.Persistence.EntityTypeConfigurations;

public sealed class VehicleOperationEntityTypeConfiguration : IEntityTypeConfiguration<VehicleOperation>
{
    public void Configure(EntityTypeBuilder<VehicleOperation> builder)
    {
        builder.ToTable(VehicleOperationMetadata.TableName);
        builder.HasKey(x => x.OperationId);
        builder.Property(x => x.Channel).HasConversion<string>();
        builder.Property(x => x.CommandName).HasMaxLength(VehicleOperationMetadata.CommandNameMaxLength);
        builder.Property(x => x.RequestFingerprint).HasMaxLength(VehicleOperationMetadata.RequestFingerprintMaxLength);
        builder.Property(x => x.ActorService).HasMaxLength(VehicleOperationMetadata.ActorServiceMaxLength);
        builder.HasIndex(x => new
        {
            x.SchoolId,
            x.VehicleId,
            x.RecordedAt,
        });
        builder
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(x => new { x.VehicleId, x.SchoolId })
            .HasPrincipalKey(x => new { x.VehicleId, x.SchoolId })
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<Maintenance>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.MaintenanceId,
                x.VehicleId,
                x.SchoolId,
            })
            .HasPrincipalKey(x => new
            {
                x.MaintenanceId,
                x.VehicleId,
                x.SchoolId,
            })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
