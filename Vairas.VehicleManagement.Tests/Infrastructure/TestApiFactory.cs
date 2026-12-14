namespace Vairas.VehicleManagement.Tests.Infrastructure;

/// <summary>
/// The service under test with its own registrations. Only the edges are replaced: the database is the test
/// database, outgoing HTTP goes to <see cref="DependencyServer"/> and the message broker is a mock.
/// </summary>
public sealed class TestApiFactory(
    string connection,
    DependencyServer dependencies,
    ServerLog serverLog,
    IEventPublisher publisher
) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // Program.cs reads the connection string before the host is built, so it is given as a host setting.
        builder.UseSetting("ConnectionStrings:VehicleManagement", connection);
        builder.ConfigureAppConfiguration(
            (_, configuration) =>
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Dependencies:AuthBaseUrl"] = DependencyServer.AuthenticationUrl + "/",
                        ["Dependencies:UserManagementBaseUrl"] = DependencyServer.UserManagementUrl + "/",
                        ["Dependencies:SchoolBaseUrl"] = DependencyServer.SchoolManagementUrl + "/",
                        ["Dependencies:SchedulingBaseUrl"] = DependencyServer.SchedulingUrl + "/",
                        ["Dependencies:ClientId"] = DependencyServer.ClientId,
                        ["Dependencies:ClientSecret"] = DependencyServer.ClientSecret,
                        ["Authentication:Authority"] = DependencyServer.AuthenticationUrl,
                        ["Authentication:Issuer"] = DependencyServer.AuthenticationUrl,
                        ["Authentication:WorkloadClients:scheduling:0"] = "vehicles.eligibility.read",
                        ["Workers:Enabled"] = "false",
                        ["Catalogue:Path"] = RepositoryFiles.Catalogue,
                    }
                )
        );
        builder.ConfigureLogging(logging => logging.AddProvider(serverLog));
        builder.ConfigureTestServices(services =>
        {
            // The addresses above stay HTTPS, as the settings require. The requests never reach a network: the
            // dependency server is the transport of the outgoing client and of the token metadata download.
            services
                .AddHttpClient(IntegrationConstants.DependenciesClientName)
                .ConfigurePrimaryHttpMessageHandler(dependencies.CreateHandler);
            foreach (var scheme in new[] { SecurityConstants.UserScheme, SecurityConstants.WorkloadScheme })
            {
                services.Configure<JwtBearerOptions>(scheme, bearer =>
                    bearer.BackchannelHttpHandler = dependencies.CreateHandler()
                );
            }

            services.RemoveAll<IEventPublisher>();
            services.AddSingleton(publisher);
        });
    }
}
