namespace Vairas.VehicleManagement.Integrations;

public interface IWorkloadTokenProvider
{
    Task<string> GetAsync(CancellationToken ct);
}
