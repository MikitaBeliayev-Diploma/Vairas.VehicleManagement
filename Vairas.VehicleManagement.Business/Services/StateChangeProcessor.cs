namespace Vairas.VehicleManagement.Business.Services;

/// <summary>
/// Carries out a state change one step at a time. A deactivation first blocks the vehicle in Scheduling and then
/// makes it inactive; a reactivation first makes it active and then releases the block. Every step is stored before
/// the next one starts, so a step that failed or was interrupted is repeated later from the stored state.
/// </summary>
public sealed class StateChangeProcessor(
    IUnitOfWork unitOfWork,
    IStateChangeOperationRepository stateChanges,
    IVehicleRepository vehicles,
    IVehicleOperationRepository operations,
    IOutboxRepository outbox,
    ISchedulingBlockClient scheduling,
    IVehicleBlockVerifier blocks,
    IVehicleAuthorizationService authorization,
    ICategoryCatalogue catalogue
) : IStateChangeProcessor
{
    /// <summary>How long one worker owns an operation; another worker may take it over afterwards.</summary>
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);

    private const int MaxRetryDelaySeconds = 300;
    private const int MaxRetryExponent = 8;
    private const int RetryJitterSeconds = 5;

    public async Task<bool> ProcessAsync(WorkItem item, CancellationToken ct)
    {
        if (!scheduling.Enabled)
        {
            return false;
        }

        var lease = Guid.NewGuid();
        var work = await ClaimAsync(item, lease, ct);
        if (work is null)
        {
            return false;
        }

        var step = work.CurrentStep;
        using var activity = new Activity("vehicle.saga.transition")
            .SetIdFormat(ActivityIdFormat.W3C)
            .AddBaggage("correlationId", work.CorrelationId)
            .Start();
        try
        {
            await RunStepAsync(step, work, item, lease, ct);
            VehicleTelemetry.SagaSteps.Add(1, new KeyValuePair<string, object?>("step", step.ToString()));
        }
        catch (Exception failure) when (!ct.IsCancellationRequested)
        {
            await HandleFailureAsync(work, item, lease, step, failure, ct);
        }

        return true;
    }

    /// <summary>
    /// Takes the operation for this worker. Returns the operation as it was stored, or null when it is finished, not
    /// due yet or owned by another worker.
    /// </summary>
    private async Task<StateChangeOperation?> ClaimAsync(WorkItem item, Guid lease, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(item.SchoolId, write: true, ct);
        var operation = await stateChanges.FindAsync(item.SchoolId, item.ItemId, ct);
        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        if (operation is null || !operation.CanBeClaimed(now))
        {
            return null;
        }

        operation.Lease(lease, now + LeaseDuration, now);
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return operation;
    }

    private Task RunStepAsync(
        SagaStatus step,
        StateChangeOperation work,
        WorkItem item,
        Guid lease,
        CancellationToken ct
    )
    {
        return step switch
        {
            SagaStatus.Pending => SaveAsync(
                item,
                lease,
                (operation, now) =>
                    operation.MoveTo(
                        operation.OperationType == StateChangeType.Deactivate
                            ? SagaStatus.Blocking
                            : SagaStatus.ApplyingVehicleState,
                        now
                    ),
                ct
            ),
            SagaStatus.Blocking => BlockSchedulingAsync(work, item, lease, ct),
            SagaStatus.SchedulingBlocked => SaveAsync(
                item,
                lease,
                (operation, now) => operation.MoveTo(SagaStatus.ApplyingVehicleState, now),
                ct
            ),
            SagaStatus.ApplyingVehicleState => ApplyVehicleStateAsync(work, item, lease, ct),
            SagaStatus.ReleasingBlock => ReleaseSchedulingBlockAsync(work, item, lease, ct),
            _ => throw new ServiceUnavailableException(ErrorMessages.UnknownStateChangeStep),
        };
    }

    private async Task BlockSchedulingAsync(StateChangeOperation work, WorkItem item, Guid lease, CancellationToken ct)
    {
        // Scheduling is asked first whether the block command already arrived: a repeated step must not block twice.
        var result = await scheduling.FindOutcomeAsync(work.SchoolId, work.OperationId, ct)
            ?? await scheduling.BlockAsync(work.SchoolId, work.OperationId, work.VehicleId, ct);
        RequireBlockOutcome(work, result);
        await SaveAsync(
            item,
            lease,
            (operation, now) =>
            {
                if (result.Status == BlockStatuses.Rejected)
                {
                    operation.Reject(result.ErrorCode ?? StateChangeFailureCodes.SchedulingConflict, now);
                }
                else
                {
                    operation.AttachBlock(result.BlockId, work.OperationId);
                    operation.MoveTo(SagaStatus.SchedulingBlocked, now);
                }
            },
            ct
        );
    }

    private static void RequireBlockOutcome(StateChangeOperation work, BlockResult result)
    {
        if (
            result.OperationId != work.OperationId
            || result.VehicleId != work.VehicleId
            || result.Status is not (BlockStatuses.Active or BlockStatuses.Rejected)
            || result.Status == BlockStatuses.Active && (result.BlockId is null || result.BlockId == Guid.Empty)
            || result.Status == BlockStatuses.Rejected && result.BlockId.HasValue
        )
        {
            throw new ServiceUnavailableException(ErrorMessages.InvalidBlockOutcome);
        }
    }

    private async Task ApplyVehicleStateAsync(
        StateChangeOperation work,
        WorkItem item,
        Guid lease,
        CancellationToken ct
    )
    {
        // The administrator who asked for the change must still be allowed to make it.
        var validUntil = await authorization.ConfirmAdministratorAsync(
            work.SchoolId,
            work.BranchId,
            work.ActorUserId,
            ct
        );
        if (work.OperationType == StateChangeType.Deactivate || work.BlockId.HasValue)
        {
            if (work.BlockOperationId is not Guid owningOperationId)
            {
                throw new ServiceUnavailableException(ErrorMessages.BlockNotVerified);
            }

            await blocks.RequireActiveBlockAsync(work.SchoolId, work.VehicleId, owningOperationId, work.BlockId, ct);
        }

        await ChangeVehicleStatusAsync(item, lease, work, validUntil, ct);
    }

    /// <summary>Changes the status of the vehicle, writes the journal entry and the event, and moves the operation on.</summary>
    private async Task ChangeVehicleStatusAsync(
        WorkItem item,
        Guid lease,
        StateChangeOperation work,
        DateTimeOffset authorityValidUntil,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(item.SchoolId, write: true, ct);
        var operation = await stateChanges.FindAsync(item.SchoolId, item.ItemId, ct) ?? throw new NotFoundException();
        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        if (!operation.IsLeasedBy(lease, now))
        {
            return;
        }

        if (authorityValidUntil <= now)
        {
            throw new ServiceUnavailableException();
        }

        var vehicle = await vehicles.FindAsync(item.SchoolId, operation.VehicleId, ct) ?? throw new NotFoundException();
        VehicleCommandValidator.RequireCurrentRevision(work.ExpectedVehicleRevision, vehicle.Revision);
        var categories = await vehicles.ListCategoriesAsync(item.SchoolId, operation.VehicleId, ct);
        VehicleCommandValidator.NormalizeCategories(categories.Select(x => x.CategoryCode).ToArray(), catalogue);
        var deactivating = operation.OperationType == StateChangeType.Deactivate;
        if (vehicle.Status != (deactivating ? VehicleStatus.Active : VehicleStatus.Inactive))
        {
            throw new UnprocessableEntityException(ErrorMessages.InvalidStateTransition);
        }

        vehicle.ChangeStatus(deactivating ? VehicleStatus.Inactive : VehicleStatus.Active, now);
        operation.CompleteVehicleChange(vehicle.Status, now);
        operations.Add(
            new VehicleOperation
            {
                OperationId = operation.OperationId,
                SchoolId = operation.SchoolId,
                VehicleId = operation.VehicleId,
                ActorUserId = operation.ActorUserId,
                Channel = Channel.Web,
                CommandName = operation.OperationType.ToString(),
                RequestFingerprint = operation.Fingerprint,
                ExpectedVehicleRevision = operation.ExpectedVehicleRevision,
                ResultingVehicleRevision = vehicle.Revision,
                Reason = operation.Reason,
                RecordedAt = now,
            }
        );
        outbox.Add(VehicleStatusChangedEventFactory.Create(operation, vehicle, now));
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task ReleaseSchedulingBlockAsync(
        StateChangeOperation work,
        WorkItem item,
        Guid lease,
        CancellationToken ct
    )
    {
        if (work.BlockId is not Guid blockId || work.BlockOperationId is not Guid blockOperationId)
        {
            throw new ServiceUnavailableException(ErrorMessages.BlockNotVerified);
        }

        // A deactivation reaches this step only to give back its own block after the vehicle change failed for good.
        var compensating = work.OperationType == StateChangeType.Deactivate;
        if (compensating && !await IsVehicleActiveAsync(item.SchoolId, work.VehicleId, ct))
        {
            // The deactivation was applied after all: the block must stay.
            await SaveAsync(item, lease, (operation, now) => operation.MoveTo(SagaStatus.Completed, now), ct);
            return;
        }

        var release = await scheduling.ReleaseAsync(
            work.SchoolId,
            blockId,
            blockOperationId,
            work.ReleaseOperationId,
            compensating ? BlockReleaseReasons.CompensateFailedTransition : BlockReleaseReasons.Reactivated,
            ct
        );
        if (
            release.Status != BlockStatuses.Released
            || release.BlockId != blockId
            || release.VehicleId != work.VehicleId
            || release.OperationId != work.ReleaseOperationId
        )
        {
            throw new ServiceUnavailableException(ErrorMessages.BlockReleaseUncertain);
        }

        await SaveAsync(
            item,
            lease,
            (operation, now) => operation.MoveTo(compensating ? SagaStatus.Rejected : SagaStatus.Completed, now),
            ct
        );
    }

    private async Task<bool> IsVehicleActiveAsync(Guid schoolId, Guid vehicleId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var vehicle = await vehicles.FindAsync(schoolId, vehicleId, ct) ?? throw new NotFoundException();
        return vehicle.Status == VehicleStatus.Active;
    }

    private async Task HandleFailureAsync(
        StateChangeOperation work,
        WorkItem item,
        Guid lease,
        SagaStatus step,
        Exception failure,
        CancellationToken ct
    )
    {
        var code = StateChangeFailureCodes.From(failure);
        await SaveAsync(
            item,
            lease,
            (operation, now) =>
            {
                // A refusal that no retry can change (the actor lost the right, the transition is invalid) ends the
                // operation. Nothing was changed yet at this step: a reactivation is simply rejected and keeps the
                // block of the inactive vehicle, while a deactivation first gives back the block it acquired
                // (ADR-007, CompensateFailedTransition).
                var final =
                    step == SagaStatus.ApplyingVehicleState
                    && failure is ForbiddenException or UnprocessableEntityException;
                if (!final)
                {
                    operation.ScheduleRetry(step, code, NextRetryAt(operation, now), now);
                }
                else if (work.OperationType == StateChangeType.Deactivate && work.BlockId.HasValue)
                {
                    operation.StartCompensation(code, now);
                }
                else
                {
                    operation.RejectFailedStep(step, code, now);
                }
            },
            ct
        );
        VehicleTelemetry.RecoveryAttempts.Add(1, new KeyValuePair<string, object?>("code", code));
    }

    private static DateTimeOffset NextRetryAt(StateChangeOperation operation, DateTimeOffset now)
    {
        return now.AddSeconds(
            Math.Min(MaxRetryDelaySeconds, Math.Pow(2, Math.Min(operation.Attempts, MaxRetryExponent)))
                + Random.Shared.Next(0, RetryJitterSeconds)
        );
    }

    /// <summary>
    /// Stores the result of a step. The change moves the operation on and gives it back. Nothing is stored when the
    /// lease was lost in the meantime: another worker owns the operation then.
    /// </summary>
    private async Task SaveAsync(
        WorkItem item,
        Guid lease,
        Action<StateChangeOperation, DateTimeOffset> change,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(item.SchoolId, write: true, ct);
        var operation = await stateChanges.FindAsync(item.SchoolId, item.ItemId, ct) ?? throw new NotFoundException();
        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        if (!operation.IsLeasedBy(lease, now))
        {
            return;
        }

        change(operation, now);
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
