namespace Vairas.VehicleManagement.Integrations;

public sealed class SchoolAuthorityClient(IDependencyTransport transport, IOptions<DependencyOptions> optionsSettings)
    : ISchoolAuthority
{
    private readonly DependencyOptions options = optionsSettings.Value;

    public Task<VehicleAuthorityResponse> ValidateAsync(VehicleAuthorityRequest request, CancellationToken ct) =>
        transport.SendAsync<VehicleAuthorityResponse>(
            options.SchoolBaseUrl,
            "internal/v1/vehicle-authority/validate",
            request,
            ct
        );
}
