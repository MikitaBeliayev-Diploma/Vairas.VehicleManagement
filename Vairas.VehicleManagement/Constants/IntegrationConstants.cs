namespace Vairas.VehicleManagement.Constants;

/// <summary>
/// Outgoing calls to other services: the HTTP client they share, the routes that are called and the fixed values
/// sent or expected in those calls. A route whose name ends with <c>Format</c> has placeholders for identifiers
/// and is filled in with <c>string.Format</c>.
/// </summary>
public static class IntegrationConstants
{
    public const string DependenciesClientName = "dependencies";
    public static readonly TimeSpan DependencyTimeout = TimeSpan.FromSeconds(5);

    // Authentication
    public const string TokenPath = "connect/token";
    public const string SessionValidationPath = "internal/v1/sessions/validate";

    // User Management
    public const string SelfProfilePath = "api/v1/users/me";
    public const string AssistantActorProfilePath = "internal/v1/profiles/assistant-actor";
    public const string UserStatusPathFormat = "internal/v1/users/{0:D}/status";
    public const string TeacherBindingPathFormat = "internal/v1/profiles/teacher/{0:D}";
    public const string ActiveUserStatus = "Active";

    // School Management
    public const string VehicleAuthorityValidationPath = "internal/v1/vehicle-authority/validate";

    // Scheduling
    public const string VehicleBlocksPath = "internal/v1/vehicle-blocks";
    public const string VehicleBlockOutcomePathFormat = VehicleBlocksPath + "/by-operation/{0:D}?schoolId={1:D}";
    public const string VehicleBlockReleasePathFormat = VehicleBlocksPath + "/{0:D}/release";
    public const string VehicleBlockReason = "Deactivation";
    public const string VehicleBlockConflictPolicy = "RejectIfFutureBookings";
}
