namespace Vairas.VehicleManagement.Business.Interfaces;

public interface ISchoolAuthority
{
    Task<VehicleAuthorityResponse> ValidateAsync(VehicleAuthorityRequest request, CancellationToken ct);
}
