namespace Vairas.VehicleManagement.Domain.Entities;

public sealed class StateChangeOperation
{
    public required Guid OperationId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid VehicleId { get; init; }
    public required Guid ActorUserId { get; init; }
    public required Guid BranchId { get; init; }
    public StateChangeType OperationType { get; init; }
    public SagaStatus Status { get; set; }
    public SagaStatus ResumeStatus { get; set; }
    public long ExpectedVehicleRevision { get; init; }
    public string Fingerprint { get; init; } = "";
    public string Reason { get; init; } = "";
    public string CorrelationId { get; init; } = "";
    public Guid? BlockId { get; set; }
    public Guid? BlockOperationId { get; set; }
    public required Guid ReleaseOperationId { get; init; }
    public VehicleStatus? ResultVehicleStatus { get; set; }
    public string? ErrorCode { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public Guid? LeaseToken { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsFinished => Status is SagaStatus.Completed or SagaStatus.Rejected;

    /// <summary>The step to carry out now: an operation in recovery resumes at the step that failed.</summary>
    public SagaStatus CurrentStep => Status == SagaStatus.NeedsRecovery ? ResumeStatus : Status;

    /// <summary>A deactivation is in the release step only to give back its own block after it was refused.</summary>
    public bool IsCompensating => OperationType == StateChangeType.Deactivate && Status == SagaStatus.ReleasingBlock;

    /// <summary>A worker may take the operation when it is not finished, is due and no other worker holds it.</summary>
    public bool CanBeClaimed(DateTimeOffset now)
    {
        return !IsFinished && NextAttemptAt <= now && !(LeaseUntil > now);
    }

    /// <summary>Gives the operation to one worker until the given moment and counts the attempt.</summary>
    public void Lease(Guid leaseToken, DateTimeOffset leaseUntil, DateTimeOffset now)
    {
        LeaseToken = leaseToken;
        LeaseUntil = leaseUntil;
        Attempts++;
        UpdatedAt = now;
    }

    public bool IsLeasedBy(Guid leaseToken, DateTimeOffset now)
    {
        return LeaseToken == leaseToken && LeaseUntil > now;
    }

    /// <summary>Remembers the Scheduling block the operation works with and the operation that acquired it.</summary>
    public void AttachBlock(Guid? blockId, Guid blockOperationId)
    {
        BlockId = blockId;
        BlockOperationId = blockOperationId;
    }

    /// <summary>
    /// Moves the operation to a step and gives it back, due at once. The error code of an earlier failed attempt is
    /// dropped, unless the operation ends rejected or is giving its block back: then the code is the reason.
    /// </summary>
    public void MoveTo(SagaStatus status, DateTimeOffset now)
    {
        Status = status;
        NextAttemptAt = now;
        if (status != SagaStatus.Rejected && !IsCompensating)
        {
            ErrorCode = null;
        }

        ReleaseLease(now);
    }

    /// <summary>Stores the new status of the vehicle and moves on: a reactivated vehicle still gives its block back.</summary>
    public void CompleteVehicleChange(VehicleStatus resultVehicleStatus, DateTimeOffset now)
    {
        ResultVehicleStatus = resultVehicleStatus;
        var blockToRelease = OperationType != StateChangeType.Deactivate && BlockId.HasValue;
        MoveTo(blockToRelease ? SagaStatus.ReleasingBlock : SagaStatus.Completed, now);
    }

    /// <summary>Ends the operation as refused, with the reason.</summary>
    public void Reject(string errorCode, DateTimeOffset now)
    {
        ErrorCode = errorCode;
        MoveTo(SagaStatus.Rejected, now);
    }

    /// <summary>Ends the operation because the given step was refused for good.</summary>
    public void RejectFailedStep(SagaStatus failedStep, string errorCode, DateTimeOffset now)
    {
        ResumeStatus = failedStep;
        Reject(errorCode, now);
    }

    /// <summary>A deactivation that was refused for good starts giving back the block it acquired.</summary>
    public void StartCompensation(string errorCode, DateTimeOffset now)
    {
        ErrorCode = errorCode;
        ResumeStatus = SagaStatus.ReleasingBlock;
        MoveTo(SagaStatus.ReleasingBlock, now);
    }

    /// <summary>
    /// Leaves the failed step to be repeated at the given moment. A failure while the block is given back does not
    /// replace the reason the deactivation was refused for.
    /// </summary>
    public void ScheduleRetry(SagaStatus failedStep, string errorCode, DateTimeOffset retryAt, DateTimeOffset now)
    {
        var compensationFailed = failedStep == SagaStatus.ReleasingBlock && OperationType == StateChangeType.Deactivate;
        if (!compensationFailed)
        {
            ErrorCode = errorCode;
        }

        Status = SagaStatus.NeedsRecovery;
        ResumeStatus = failedStep;
        NextAttemptAt = retryAt;
        ReleaseLease(now);
    }

    private void ReleaseLease(DateTimeOffset now)
    {
        LeaseToken = null;
        LeaseUntil = null;
        UpdatedAt = now;
    }
}
