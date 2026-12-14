namespace Vairas.VehicleManagement.Business.Interfaces;

public interface IUserProfileClient
{
    /// <summary>Throws <see cref="ForbiddenException"/> when the user is not active.</summary>
    Task RequireActiveAsync(Guid userId, CancellationToken ct);
    Task<ProfileBinding> GetTeacherBindingAsync(Guid teacherId, CancellationToken ct);
}
