namespace Vairas.VehicleManagement.Persistence.EntityTypeConfigurations;

public sealed class TeacherAssignmentEntityTypeConfiguration : IEntityTypeConfiguration<TeacherAssignment>
{
    public void Configure(EntityTypeBuilder<TeacherAssignment> builder)
    {
        builder.ToTable(TeacherAssignmentMetadata.TableName);
        builder.HasKey(x => new
        {
            x.VehicleId,
            x.SchoolId,
            x.TeacherId,
        });
        builder.HasIndex(x => new { x.SchoolId, x.TeacherId });
        builder.HasIndex(x => new { x.SchoolId, x.SchoolMembershipId });
        builder
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(x => new { x.VehicleId, x.SchoolId })
            .HasPrincipalKey(x => new { x.VehicleId, x.SchoolId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
