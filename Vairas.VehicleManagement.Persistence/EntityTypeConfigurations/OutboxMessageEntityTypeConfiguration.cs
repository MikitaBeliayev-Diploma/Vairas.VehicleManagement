namespace Vairas.VehicleManagement.Persistence.EntityTypeConfigurations;

public sealed class OutboxMessageEntityTypeConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable(OutboxMessageMetadata.TableName);
        builder.HasKey(x => x.MessageId);
        builder.Property(x => x.EventType).HasMaxLength(OutboxMessageMetadata.EventTypeMaxLength);
        builder.Property(x => x.CorrelationId).HasMaxLength(OutboxMessageMetadata.CorrelationIdMaxLength);
        builder.HasIndex(x => new { x.NextAttemptAt, x.LeaseUntil }).HasFilter("published_at IS NULL");
        builder
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(x => new { x.VehicleId, x.SchoolId })
            .HasPrincipalKey(x => new { x.VehicleId, x.SchoolId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
