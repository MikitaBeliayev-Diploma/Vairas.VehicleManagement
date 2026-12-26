namespace Vairas.VehicleManagement.Configuration.Options;

/// <summary>Outside Development/Testing the host filter must name explicit hosts instead of "*".</summary>
public sealed class AllowedHostsValidator(IConfiguration configuration, IHostEnvironment environment)
    : IValidateOptions<HostFilteringOptions>
{
    public ValidateOptionsResult Validate(string? name, HostFilteringOptions options)
    {
        return
            !environment.IsDevelopment()
            && !environment.IsEnvironment(ConfigurationConstants.TestingEnvironment)
            && configuration[ConfigurationConstants.AllowedHostsKey] is null or "" or "*"
            ? ValidateOptionsResult.Fail("Configure AllowedHosts for production.")
            : ValidateOptionsResult.Success;
    }
}
