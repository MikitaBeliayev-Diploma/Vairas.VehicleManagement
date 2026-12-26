namespace Vairas.VehicleManagement.Persistence.EntityTypeConfigurations;

public sealed class VehicleCategoryEntityTypeConfiguration : IEntityTypeConfiguration<VehicleCategory>
{
    public void Configure(EntityTypeBuilder<VehicleCategory> builder)
    {
        builder.ToTable(VehicleCategoryMetadata.TableName);
        builder.HasKey(x => new
        {
            x.VehicleId,
            x.SchoolId,
            x.CategoryCode,
        });
        builder.Property(x => x.CategoryCode).HasMaxLength(VehicleCategoryMetadata.CategoryCodeMaxLength);
        builder
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(x => new { x.VehicleId, x.SchoolId })
            .HasPrincipalKey(x => new { x.VehicleId, x.SchoolId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
