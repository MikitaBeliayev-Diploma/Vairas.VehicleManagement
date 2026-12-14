namespace Vairas.VehicleManagement.Domain.Metadata;

public static class VehicleMetadata
{
    public const string TableName = "vehicle";

    public const int RegistrationCountryCodeLength = 2;
    public const int RegistrationNumberMaxLength = 32;
    public const int ManufacturerMaxLength = 100;
    public const int ModelMaxLength = 100;

    /// <summary>The year of the first automobile; nothing older can be a vehicle.</summary>
    public const int EarliestManufactureYear = 1886;
}
