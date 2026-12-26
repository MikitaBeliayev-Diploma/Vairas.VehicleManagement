namespace Vairas.VehicleManagement.Domain.Metadata;

public static class CommandRequestMetadata
{
    public const string TableName = "command_request";

    public const int IdempotencyKeyMinLength = 8;
    public const int IdempotencyKeyMaxLength = 128;
    public const int CommandNameMaxLength = 80;
    public const int FingerprintMaxLength = 64;
}
