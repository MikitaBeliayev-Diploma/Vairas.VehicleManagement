namespace Vairas.VehicleManagement.Persistence.EntityTypeConfigurations;

public sealed class CommandRequestEntityTypeConfiguration : IEntityTypeConfiguration<CommandRequest>
{
    public void Configure(EntityTypeBuilder<CommandRequest> builder)
    {
        builder.ToTable(CommandRequestMetadata.TableName);
        builder.HasKey(x => x.RequestId);
        // One actor can use an idempotency key once per command.
        builder
            .HasIndex(x => new
            {
                x.SchoolId,
                x.ActorUserId,
                x.CommandName,
                x.IdempotencyKey,
            })
            .IsUnique();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(CommandRequestMetadata.IdempotencyKeyMaxLength);
        builder.Property(x => x.CommandName).HasMaxLength(CommandRequestMetadata.CommandNameMaxLength);
        builder.Property(x => x.Fingerprint).HasMaxLength(CommandRequestMetadata.FingerprintMaxLength);
        builder
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(x => new { x.VehicleId, x.SchoolId })
            .HasPrincipalKey(x => new { x.VehicleId, x.SchoolId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
