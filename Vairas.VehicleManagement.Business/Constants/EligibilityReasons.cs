namespace Vairas.VehicleManagement.Business.Constants;

/// <summary>Why a vehicle cannot be used for a lesson. Returned to Scheduling in the eligibility answer.</summary>
public static class EligibilityReasons
{
    public const string StatusNotActive = "STATUS_NOT_ACTIVE";
    public const string CategoryNotSupported = "CATEGORY_NOT_SUPPORTED";
    public const string TeacherNotAssigned = "TEACHER_NOT_ASSIGNED";
    public const string BranchMismatch = "BRANCH_MISMATCH";
}
