namespace Vairas.VehicleManagement.Persistence.EntityTypeConfigurations;

public sealed class VehicleEntityTypeConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable(VehicleMetadata.TableName);
        builder.HasKey(x => x.VehicleId);
        // The other tables refer to a vehicle together with its school, so a row can never point into another school.
        builder.HasAlternateKey(x => new { x.VehicleId, x.SchoolId });
        builder
            .HasIndex(x => new
            {
                x.SchoolId,
                x.RegistrationCountryCode,
                x.RegistrationNumber,
            })
            .IsUnique();
        builder.HasIndex(x => new
        {
            x.SchoolId,
            x.BranchId,
            x.Status,
        });
        builder.Property(x => x.RegistrationCountryCode).HasMaxLength(VehicleMetadata.RegistrationCountryCodeLength);
        builder.Property(x => x.RegistrationNumber).HasMaxLength(VehicleMetadata.RegistrationNumberMaxLength);
        builder.Property(x => x.Manufacturer).HasMaxLength(VehicleMetadata.ManufacturerMaxLength);
        builder.Property(x => x.Model).HasMaxLength(VehicleMetadata.ModelMaxLength);
        builder.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(1L);
        builder.Property(x => x.Transmission).HasConversion<string>();
        builder.Property(x => x.Status).HasConversion<string>().HasDefaultValue(VehicleStatus.Inactive);
    }
}
