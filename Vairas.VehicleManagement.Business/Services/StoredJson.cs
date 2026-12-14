namespace Vairas.VehicleManagement.Business.Services;

/// <summary>
/// The JSON form of everything the service stores or hashes: saved command results, event payloads and command
/// fingerprints. Changing these options changes what was already written to the database.
/// </summary>
public static class StoredJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };
}
