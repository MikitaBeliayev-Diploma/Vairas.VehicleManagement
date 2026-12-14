namespace Vairas.VehicleManagement.Tests;

public sealed class TestCatalogue : ICategoryCatalogue
{
    public string Version => "synthetic-unit-v1";

    public bool Contains(string code) => code is "B" or "BE";
}
