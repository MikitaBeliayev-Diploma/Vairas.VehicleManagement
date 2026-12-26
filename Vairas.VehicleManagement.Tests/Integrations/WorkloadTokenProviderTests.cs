namespace Vairas.VehicleManagement.Tests.Integrations;

[TestFixture, Category("Unit")]
public sealed class WorkloadTokenProviderTests
{
    [Test]
    public async Task OAuth_wire_names_are_parsed_and_token_is_cached()
    {
        var requests = 0;
        using var client = new HttpClient(
            DependencyTransport.Answering(request =>
            {
                requests++;
                Assert.That(request.RequestUri!.AbsolutePath, Is.EqualTo("/connect/token"));
                var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                Assert.That(body, Does.Contain("grant_type=client_credentials"));
                return DependencyTransport.Json(
                    "{\"access_token\":\"synthetic-token\",\"token_type\":\"Bearer\",\"expires_in\":300}"
                );
            })
        );
        using var tokens = new WorkloadTokenProvider(
            DependencyTransport.FactoryOf(client),
            Options.Create(new DependencyOptions { ClientSecret = "synthetic" }),
            new FakeTimeProvider(new DateTimeOffset(2026, 11, 24, 10, 0, 0, TimeSpan.Zero))
        );
        Assert.That(await tokens.GetAsync(default), Is.EqualTo("synthetic-token"));
        Assert.That(await tokens.GetAsync(default), Is.EqualTo("synthetic-token"));
        Assert.That(requests, Is.EqualTo(1));
    }
}
