namespace Vairas.VehicleManagement.Mappings;

public static class VehicleEligibilityMappings
{
    public static VehicleEligibilityResponse ToResponse(this VehicleEligibilityDto eligibility)
    {
        return new(
            eligibility.VehicleId,
            eligibility.Eligible,
            eligibility.VehicleStatus,
            eligibility.VehicleVersion,
            eligibility.Reasons
        );
    }

    public static SchedulingVehicleSnapshotResponse ToResponse(this SchedulingVehicleSnapshotDto snapshot)
    {
        return new(
            snapshot.VehicleId,
            snapshot.SchoolId,
            snapshot.TeacherId,
            snapshot.BranchId,
            snapshot.Category,
            snapshot.Revision,
            snapshot.Eligible,
            snapshot.GateSupported,
            snapshot.ValidUntil
        );
    }

    public static VehicleOwnershipSnapshotResponse ToResponse(this VehicleOwnershipSnapshotDto snapshot)
    {
        return new(
            snapshot.VehicleId,
            snapshot.SchoolId,
            snapshot.Revision,
            snapshot.GateSupported,
            snapshot.ValidUntil
        );
    }
}
