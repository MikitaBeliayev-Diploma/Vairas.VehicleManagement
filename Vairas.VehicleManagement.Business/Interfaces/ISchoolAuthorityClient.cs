namespace Vairas.VehicleManagement.Business.Interfaces;

public interface ISchoolAuthorityClient
{
    Task<VehicleAuthorityResult> ValidateAsync(VehicleAuthorityRequest request, CancellationToken ct);
}
