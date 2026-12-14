namespace Vairas.VehicleManagement.Tests;

public sealed class VehicleFactory(PostgresEnvironment environment, SecurityKey key) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // Program.cs reads the connection string before the host is built, so it is given as a host setting.
        builder.UseSetting("ConnectionStrings:VehicleManagement", environment.RuntimeConnection);
        builder.ConfigureAppConfiguration(
            (_, config) =>
                config.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Dependencies:ClientSecret"] = "synthetic-test-credential",
                        ["Authentication:Authority"] = "https://identity.test",
                        ["Authentication:Issuer"] = "https://identity.test",
                        ["Authentication:WorkloadClients:scheduling:0"] = "vehicles.eligibility.read",
                        ["Workers:Enabled"] = "false",
                        ["Catalogue:Path"] = Path.Combine(
                            PostgresEnvironment.Root,
                            "Vairas.VehicleManagement/catalogue/demo-categories.json"
                        ),
                    }
                )
        );
        builder.ConfigureLogging(logging => logging.AddProvider(environment.ServerLog));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISchoolAuthorityClient>();
            services.AddSingleton<ISchoolAuthorityClient>(environment.Authority);
            services.RemoveAll<IUserProfileClient>();
            services.AddSingleton<IUserProfileClient>(environment.Users);
            services.RemoveAll<ISchedulingBlockClient>();
            services.AddSingleton<ISchedulingBlockClient>(environment.Gate);
            services.RemoveAll<IEventPublisher>();
            services.AddSingleton<IEventPublisher>(environment.Publisher);
            services.RemoveAll<IVehicleActorFactory>();
            services.AddSingleton<IVehicleActorFactory>(new ActorFactory(environment));
            foreach (var scheme in new[] { "User", "Workload" })
            {
                services.Configure<JwtBearerOptions>(scheme, o =>
                {
                    o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(
                        new() { Issuer = "https://identity.test", SigningKeys = { key } }
                    );
                });
            }
        });
    }

    private sealed class ActorFactory(PostgresEnvironment environment) : IVehicleActorFactory
    {
        public Task<VehicleActor> CreateAsync(Microsoft.AspNetCore.Http.HttpContext http, CancellationToken ct) =>
            Task.FromResult(new VehicleActor(environment.Administrator, DateTimeOffset.UtcNow.AddMinutes(5)));
    }
}
