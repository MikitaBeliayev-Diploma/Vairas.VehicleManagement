namespace Vairas.VehicleManagement.Integrations;

public sealed class SchoolAuthorityClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    IOptions<DependencyOptions> options
) : DependencyClient(http, tokens), ISchoolAuthorityClient
{
    public Task<VehicleAuthorityResult> ValidateAsync(VehicleAuthorityRequest request, CancellationToken ct)
    {
        return PostAsync<VehicleAuthorityResult>(
            options.Value.SchoolBaseUrl,
            IntegrationConstants.VehicleAuthorityValidationPath,
            request,
            ct
        );
    }
}
