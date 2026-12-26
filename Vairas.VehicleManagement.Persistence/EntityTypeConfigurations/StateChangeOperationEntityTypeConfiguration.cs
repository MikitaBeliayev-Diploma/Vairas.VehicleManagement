namespace Vairas.VehicleManagement.Persistence.EntityTypeConfigurations;

public sealed class StateChangeOperationEntityTypeConfiguration : IEntityTypeConfiguration<StateChangeOperation>
{
    public void Configure(EntityTypeBuilder<StateChangeOperation> builder)
    {
        builder.ToTable(StateChangeOperationMetadata.TableName);
        builder.HasKey(x => x.OperationId);
        builder
            .Property(x => x.OperationType)
            .HasConversion<string>()
            .HasMaxLength(StateChangeOperationMetadata.OperationTypeMaxLength);
        builder
            .Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(StateChangeOperationMetadata.StatusMaxLength);
        builder
            .Property(x => x.ResumeStatus)
            .HasConversion<string>()
            .HasMaxLength(StateChangeOperationMetadata.StatusMaxLength);
        builder.Property(x => x.ResultVehicleStatus).HasConversion<string>();
        builder.Property(x => x.Fingerprint).HasMaxLength(StateChangeOperationMetadata.FingerprintMaxLength);
        builder.Property(x => x.Reason).HasMaxLength(StateChangeOperationMetadata.ReasonMaxLength);
        builder.Property(x => x.CorrelationId).HasMaxLength(StateChangeOperationMetadata.CorrelationIdMaxLength);
        builder.Property(x => x.ErrorCode).HasMaxLength(StateChangeOperationMetadata.ErrorCodeMaxLength);
        // A vehicle has at most one unfinished state change.
        builder
            .HasIndex(x => new { x.SchoolId, x.VehicleId })
            .IsUnique()
            .HasFilter("status NOT IN ('Completed','Rejected')");
        builder
            .HasIndex(x => new { x.NextAttemptAt, x.LeaseUntil })
            .HasFilter("status NOT IN ('Completed','Rejected')");
        builder
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(x => new { x.VehicleId, x.SchoolId })
            .HasPrincipalKey(x => new { x.VehicleId, x.SchoolId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
