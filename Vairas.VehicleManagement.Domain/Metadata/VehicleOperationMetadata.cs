namespace Vairas.VehicleManagement.Domain.Metadata;

public static class VehicleOperationMetadata
{
    public const string TableName = "vehicle_operation";

    public const int CommandNameMaxLength = 80;
    public const int RequestFingerprintMaxLength = 64;
    public const int ActorServiceMaxLength = 120;
}
