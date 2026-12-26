namespace Vairas.VehicleManagement.Business.Services;

public sealed class VehicleEligibilityService(
    IUnitOfWork unitOfWork,
    IVehicleRepository vehicles,
    IStateChangeOperationRepository stateChanges,
    IVehicleAuthorizationService authorization,
    ISchedulingBlockClient scheduling,
    ICategoryCatalogue catalogue,
    TimeProvider clock
) : IVehicleEligibilityService
{
    /// <summary>Scheduling may rely on a snapshot for this long at most.</summary>
    private static readonly TimeSpan SnapshotLifetime = TimeSpan.FromSeconds(15);

    public async Task<VehicleEligibilityDto> GetEligibilityAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid branchId,
        Guid teacherId,
        string category,
        CancellationToken ct
    )
    {
        return (await EvaluateAsync(schoolId, vehicleId, branchId, teacherId, category, ct)).Eligibility;
    }

    public async Task<SchedulingVehicleSnapshotDto> GetSchedulingSnapshotAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid branchId,
        Guid teacherId,
        string category,
        CancellationToken ct
    )
    {
        var (eligibility, sourceValidUntil) = await EvaluateAsync(
            schoolId,
            vehicleId,
            branchId,
            teacherId,
            category,
            ct
        );
        var snapshotValidUntil = clock.GetUtcNow() + SnapshotLifetime;
        return new(
            vehicleId,
            schoolId,
            teacherId,
            branchId,
            category.ToUpperInvariant(),
            eligibility.VehicleVersion,
            eligibility.Eligible,
            scheduling.Enabled,
            sourceValidUntil < snapshotValidUntil ? sourceValidUntil : snapshotValidUntil
        );
    }

    public async Task<VehicleOwnershipSnapshotDto> GetOwnershipSnapshotAsync(
        Guid schoolId,
        Guid vehicleId,
        CancellationToken ct
    )
    {
        VehicleCommandValidator.RequireId(schoolId);
        VehicleCommandValidator.RequireId(vehicleId);
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var vehicle = await FindVehicleAsync(schoolId, vehicleId, ct);
        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        return new(vehicleId, schoolId, vehicle.Revision, scheduling.Enabled, now + SnapshotLifetime);
    }

    /// <summary>
    /// Reads the vehicle, asks the other services whether its branch and teacher are still in good standing, and
    /// then reads the vehicle again: a database transaction is never held open during a remote call, so the second
    /// read proves that nothing changed in between.
    /// </summary>
    private async Task<(VehicleEligibilityDto Eligibility, DateTimeOffset ValidUntil)> EvaluateAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid branchId,
        Guid teacherId,
        string category,
        CancellationToken ct
    )
    {
        VehicleCommandValidator.RequireId(schoolId);
        VehicleCommandValidator.RequireId(vehicleId);
        VehicleCommandValidator.RequireId(branchId);
        VehicleCommandValidator.RequireId(teacherId);
        category = VehicleCommandValidator.NormalizeCategoryCode(category);

        Vehicle vehicle;
        bool supportsCategory;
        TeacherAssignment? assignment;
        bool stateChangePending;
        await using (var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct))
        {
            vehicle = await FindVehicleAsync(schoolId, vehicleId, ct);
            supportsCategory =
                catalogue.Contains(category) && await vehicles.HasCategoryAsync(schoolId, vehicleId, category, ct);
            assignment = await vehicles.FindTeacherAssignmentAsync(schoolId, vehicleId, teacherId, ct);
            stateChangePending = await stateChanges.HasUnfinishedAsync(schoolId, vehicleId, ct);
        }

        var source = await authorization.VerifySourceAsync(schoolId, vehicle.BranchId, assignment, ct);

        await using (var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct))
        {
            var current = await FindVehicleAsync(schoolId, vehicleId, ct);
            if (current.Revision != vehicle.Revision || source.ValidUntil <= await unitOfWork.GetDatabaseTimeAsync(ct))
            {
                throw new ServiceUnavailableException();
            }

            stateChangePending |= await stateChanges.HasUnfinishedAsync(schoolId, vehicleId, ct);
        }

        var reasons = new List<string>();
        if (vehicle.Status != VehicleStatus.Active || stateChangePending || !source.Allowed)
        {
            reasons.Add(EligibilityReasons.StatusNotActive);
        }

        if (!supportsCategory)
        {
            reasons.Add(EligibilityReasons.CategoryNotSupported);
        }

        if (assignment is null || !source.Allowed)
        {
            reasons.Add(EligibilityReasons.TeacherNotAssigned);
        }

        if (vehicle.BranchId != branchId)
        {
            reasons.Add(EligibilityReasons.BranchMismatch);
        }

        var eligibility = new VehicleEligibilityDto(
            vehicleId,
            reasons.Count == 0,
            vehicle.Status,
            vehicle.Revision,
            reasons.ToArray()
        );
        return (eligibility, source.ValidUntil);
    }

    private async Task<Vehicle> FindVehicleAsync(Guid schoolId, Guid vehicleId, CancellationToken ct)
    {
        return await vehicles.FindAsync(schoolId, vehicleId, ct) ?? throw new NotFoundException();
    }
}
