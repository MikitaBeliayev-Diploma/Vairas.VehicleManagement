namespace Vairas.VehicleManagement.Business.Constants;

/// <summary>
/// Names of the commands. They are stored in the idempotency records and in the journal and are part of the command
/// fingerprint, so a value must never change.
/// </summary>
public static class CommandNames
{
    public const string CreateVehicle = "CreateVehicle";
    public const string UpdateVehicle = "UpdateVehicle";
    public const string ReplaceCategories = "ReplaceCategories";
    public const string ReplaceTeacherAssignments = "ReplaceTeacherAssignments";
    public const string StateChange = "StateChange";
}
