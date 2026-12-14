namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IUserProfiles
{
    Task RequireActiveAsync(Guid userId, CancellationToken ct);
    Task<ProfileBinding> TeacherAsync(Guid teacherId, CancellationToken ct);
}
