namespace Vairas.VehicleManagement.Tests.Configuration;

[TestFixture, Category("Unit")]
public sealed class CategoryCatalogueTests
{
    [Test]
    public void Production_rejects_synthetic_catalogue_while_testing_can_use_it()
    {
        var config = Options.Create(new CatalogueOptions { Path = RepositoryFiles.Catalogue });
        Assert.Throws<InvalidOperationException>(() => new CategoryCatalogue(config, Environment("Production")));
        var testing = new CategoryCatalogue(config, Environment("Testing"));
        Assert.That(testing.Contains("B"), Is.True);
        Assert.That(testing.Contains("UNKNOWN"), Is.False);
    }

    private static IHostEnvironment Environment(string name)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(x => x.EnvironmentName).Returns(name);
        environment.SetupGet(x => x.ApplicationName).Returns("tests");
        environment.SetupGet(x => x.ContentRootPath).Returns(RepositoryFiles.Root);
        environment.SetupGet(x => x.ContentRootFileProvider).Returns(new NullFileProvider());
        return environment.Object;
    }
}
