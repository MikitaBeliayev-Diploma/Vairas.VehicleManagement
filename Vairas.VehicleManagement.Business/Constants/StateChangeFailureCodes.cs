namespace Vairas.VehicleManagement.Business.Constants;

/// <summary>
/// Why a state change stopped. The code is stored with the operation and returned in its <c>errorCode</c>. It is
/// chosen from the kind of the failure; a refusal by Scheduling keeps the code Scheduling sent.
/// </summary>
public static class StateChangeFailureCodes
{
    public const string AccessDenied = "ACCESS_DENIED";
    public const string AuthenticationRequired = "AUTHENTICATION_REQUIRED";
    public const string BusinessRuleRejected = "BUSINESS_RULE_REJECTED";
    public const string DependencyUnavailable = "DEPENDENCY_UNAVAILABLE";
    public const string NotFound = "NOT_FOUND";
    public const string ResourceConflict = "RESOURCE_CONFLICT";
    public const string SchedulingConflict = "SCHEDULING_CONFLICT";
    public const string ValidationFailed = "VALIDATION_FAILED";

    /// <summary>Anything that is not an expected error is treated as a dependency that did not answer.</summary>
    public static string From(Exception failure)
    {
        return failure switch
        {
            BadRequestException => ValidationFailed,
            UnauthorizedException => AuthenticationRequired,
            ForbiddenException => AccessDenied,
            NotFoundException => NotFound,
            ConflictException => ResourceConflict,
            UnprocessableEntityException => BusinessRuleRejected,
            _ => DependencyUnavailable,
        };
    }
}
