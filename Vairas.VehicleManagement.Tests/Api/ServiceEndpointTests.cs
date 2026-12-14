namespace Vairas.VehicleManagement.Tests.Api;

/// <summary>The routes that describe the service itself: the OpenAPI document and the health checks.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class ServiceEndpointTests : IntegrationTestBase
{
    [Test]
    public async Task OpenAPI_health_and_migration_rerun_are_verified()
    {
        using var openApi = await Env.Client.GetAsync("/openapi/v1.json");
        Assert.That(openApi.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var json = await openApi.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var parsed = OpenApiDocument.Parse(json, "json");
        Assert.That(parsed.Diagnostic!.Errors, Is.Empty);
        Assert.That(parsed.Document!.Validate(ValidationRuleSet.GetDefaultRuleSet()).ToArray(), Is.Empty);
        Assert.That(document.RootElement.GetProperty("paths").EnumerateObject().Count(), Is.EqualTo(9));
        Assert.That(json, Does.Contain("requestVehicleStateChange"));
        Directory.CreateDirectory(Path.GetDirectoryName(RepositoryFiles.OpenApiExport)!);
        await File.WriteAllTextAsync(RepositoryFiles.OpenApiExport, json);
        Assert.That((await Env.Client.GetAsync("/health/live")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Env.Client.GetAsync("/health/ready")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        await using var db = Env.Database.OwnerDb();
        await db.Database.MigrateAsync();
        Assert.That(await db.Database.GetPendingMigrationsAsync(), Is.Empty);
        await Env.Database.ApplyGrantsAsync();
        Assert.That(
            await TestDatabase.ScalarAsync(
                Env.Database.OwnerConnection,
                "SELECT count(*) FROM information_schema.tables WHERE table_schema='public' AND table_name<>'__EFMigrationsHistory'"
            ),
            Is.EqualTo("8")
        );
        Assert.That(Env.Database.ServerVersion, Does.Contain("PostgreSQL 17"));
    }
}
