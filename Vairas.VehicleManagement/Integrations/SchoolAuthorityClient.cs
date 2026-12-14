namespace Vairas.VehicleManagement.Integrations;

public sealed class SchoolAuthorityClient(IDependencyTransport transport, IOptions<DependencyOptions> optionsSettings)
    : ISchoolAuthorityClient
{
    private readonly DependencyOptions options = optionsSettings.Value;

    public Task<VehicleAuthorityResult> ValidateAsync(VehicleAuthorityRequest request, CancellationToken ct) =>
        transport.SendAsync<VehicleAuthorityResult>(
            options.SchoolBaseUrl,
            "internal/v1/vehicle-authority/validate",
            request,
            ct
        );
}
