namespace Vairas.VehicleManagement.Domain.Metadata;

public static class StateChangeOperationMetadata
{
    public const string TableName = "vehicle_state_change_operation";

    public const int OperationTypeMaxLength = 32;
    public const int StatusMaxLength = 32;
    public const int FingerprintMaxLength = 64;
    public const int ReasonMaxLength = 1000;
    public const int CorrelationIdMaxLength = 128;
    public const int ErrorCodeMaxLength = 120;
}
