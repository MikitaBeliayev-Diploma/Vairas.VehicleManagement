namespace Vairas.VehicleManagement.Configuration;

/// <summary>The content of the category catalogue file.</summary>
internal sealed record CatalogueFile(
    string Version,
    string Source,
    bool Synthetic,
    bool Verified,
    DateTimeOffset? ReviewedAt,
    string[] Codes
);
