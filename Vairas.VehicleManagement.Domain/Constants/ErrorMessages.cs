namespace Vairas.VehicleManagement.Domain.Constants;

/// <summary>Messages of the expected errors. They are shown to clients and must not carry internal details.</summary>
public static class ErrorMessages
{
    public const string AccessDenied = "Access denied.";
    public const string AuthenticationRequired = "Authentication required.";
    public const string BlockNotVerified = "The Scheduling block of this vehicle could not be verified.";
    public const string BlockOutcomeUnknown = "Scheduling did not report what happened to the block request.";
    public const string BlockReleaseUncertain = "Scheduling did not confirm the release of the block.";
    public const string BrokerNotConfigured = "The message broker is not configured.";
    public const string BusinessRuleRejected = "The command violates a business rule.";
    public const string CategoryNotSupported = "The category is not in the category catalogue.";
    public const string DependencyUnavailable = "A required dependency is unavailable.";
    public const string IdempotencyKeyReused = "The idempotency key was already used for a different request.";
    public const string InvalidBlockOutcome = "Scheduling answered the block request with an unexpected result.";
    public const string InvalidIdentity = "A valid user token with a session is required.";
    public const string InvalidStateTransition = "The current status of the vehicle does not allow this change.";
    public const string NotFound = "Resource not found or not visible.";
    public const string RegistrationAlreadyUsed = "A vehicle with this registration already exists in the school.";
    public const string RequestNotValid = "The request is not valid.";
    public const string ResourceConflict = "The request conflicts with the current state of the resource.";
    public const string RevisionConflict = "The vehicle has changed since it was read.";
    public const string SchedulingNotConnected = "Status changes are unavailable until Scheduling is connected.";
    public const string SessionInvalid = "The session is not active.";
    public const string StateChangeInProgress = "A status change of this vehicle is already in progress.";
    public const string UnknownStateChangeStep = "The status change is in a step the service does not know.";
    public const string VehicleMustBeInactive = "Only an inactive vehicle can be edited this way.";
    public const string VehicleOriginNotVerified = "The history of this vehicle could not be verified.";
}
