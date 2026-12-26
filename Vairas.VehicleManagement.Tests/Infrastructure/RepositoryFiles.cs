namespace Vairas.VehicleManagement.Tests.Infrastructure;

/// <summary>Files of the repository the tests read or write, found from the folder of the test assembly.</summary>
public static class RepositoryFiles
{
    public static string Root { get; } = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));

    /// <summary>The synthetic category catalogue of local runs.</summary>
    public static string Catalogue { get; } =
        Path.Combine(Root, "Vairas.VehicleManagement/catalogue/demo-categories.json");

    public static string RuntimeGrants { get; } = Path.Combine(Root, "database/runtime-grants.sql");

    /// <summary>The exported OpenAPI document. A test rewrites it from the running service.</summary>
    public static string OpenApiExport { get; } = Path.Combine(Root, "api/vehicle-management.openapi.json");
}
