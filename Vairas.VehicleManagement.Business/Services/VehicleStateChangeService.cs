namespace Vairas.VehicleManagement.Business.Services;

/// <summary>
/// Accepts requests to deactivate or reactivate a vehicle and reports how far they are. The change itself is carried
/// out afterwards, step by step, by <see cref="StateChangeProcessor"/>.
/// </summary>
public sealed class VehicleStateChangeService(
    IUnitOfWork unitOfWork,
    IVehicleRepository vehicles,
    IStateChangeOperationRepository stateChanges,
    ICommandRequestRepository commandRequests,
    IVehicleBlockVerifier blocks,
    IVehicleAuthorizationService authorization,
    ISchedulingBlockClient scheduling
) : IVehicleStateChangeService
{
    public async Task<StateChangeOperationDto> RequestStateChangeAsync(
        RequestStateChangeCommand command,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        // The order of the checks decides which error the client sees; keep it.
        var key = VehicleCommandValidator.RequireIdempotencyKey(command.IdempotencyKey);
        VehicleCommandValidator.RequireId(command.VehicleId);
        VehicleCommandValidator.RequireRevision(command.ExpectedVehicleRevision);
        if (!Enum.IsDefined(command.OperationType))
        {
            throw new BadRequestException();
        }

        command = command with
        {
            Reason = VehicleCommandValidator.NormalizeText(
                command.Reason,
                StateChangeOperationMetadata.ReasonMaxLength
            ),
        };
        var fingerprint = CommandFingerprint.Compute(command);
        actor = await authorization.AuthorizeAdministratorAsync(command.SchoolId, null, actor, ct);

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var vehicle = await vehicles.FindAsync(command.SchoolId, command.VehicleId, ct)
            ?? throw new NotFoundException();
        var accepted = await FindAcceptedAsync(command.SchoolId, actor, key, fingerprint, ct);
        if (accepted is not null)
        {
            return accepted.ToDto();
        }

        if (!scheduling.Enabled)
        {
            throw new ServiceUnavailableException(ErrorMessages.SchedulingNotConnected);
        }

        if (await stateChanges.HasUnfinishedAsync(command.SchoolId, command.VehicleId, ct))
        {
            throw new ConflictException(ErrorMessages.StateChangeInProgress);
        }

        VehicleCommandValidator.RequireCurrentRevision(command.ExpectedVehicleRevision, vehicle.Revision);
        var requiredStatus =
            command.OperationType == StateChangeType.Deactivate ? VehicleStatus.Active : VehicleStatus.Inactive;
        if (vehicle.Status != requiredStatus)
        {
            throw new UnprocessableEntityException(ErrorMessages.InvalidStateTransition);
        }

        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        authorization.RequireValidSession(actor, now);
        var operation = new StateChangeOperation
        {
            OperationId = Guid.NewGuid(),
            SchoolId = command.SchoolId,
            VehicleId = command.VehicleId,
            BranchId = vehicle.BranchId,
            ActorUserId = actor.UserId,
            OperationType = command.OperationType,
            Status = SagaStatus.Pending,
            ResumeStatus = SagaStatus.Pending,
            ExpectedVehicleRevision = vehicle.Revision,
            Fingerprint = fingerprint,
            Reason = command.Reason,
            CorrelationId = VehicleCommandValidator.NormalizeText(
                command.CorrelationId,
                StateChangeOperationMetadata.CorrelationIdMaxLength
            ),
            ReleaseOperationId = Guid.NewGuid(),
            CreatedAt = now,
            UpdatedAt = now,
            NextAttemptAt = now,
        };
        if (command.OperationType == StateChangeType.Reactivate)
        {
            // A reactivation gives back the block its deactivation acquired; a vehicle that was never active has none.
            var deactivation = await blocks.FindBlockingDeactivationAsync(command.SchoolId, command.VehicleId, ct);
            if (deactivation is not null)
            {
                operation.BlockId = deactivation.BlockId;
                operation.BlockOperationId = deactivation.OperationId;
            }
        }

        stateChanges.Add(operation);
        commandRequests.Add(
            new CommandRequest
            {
                RequestId = operation.OperationId,
                SchoolId = command.SchoolId,
                ActorUserId = actor.UserId,
                CommandName = CommandNames.StateChange,
                IdempotencyKey = key,
                Fingerprint = fingerprint,
                VehicleId = command.VehicleId,
                CreatedAt = now,
            }
        );
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return operation.ToDto();
    }

    public async Task<StateChangeOperationDto> GetStateChangeAsync(
        Guid schoolId,
        Guid vehicleId,
        Guid operationId,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        VehicleCommandValidator.RequireId(vehicleId);
        VehicleCommandValidator.RequireId(operationId);
        actor = await authorization.AuthorizeAdministratorAsync(schoolId, null, actor, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var operation = await stateChanges.FindForVehicleAsync(schoolId, vehicleId, operationId, ct)
            ?? throw new NotFoundException();
        authorization.RequireValidSession(actor, await unitOfWork.GetDatabaseTimeAsync(ct));
        return operation.ToDto();
    }

    /// <summary>The operation the same request already created under the same key, or null when the request is new.</summary>
    private async Task<StateChangeOperation?> FindAcceptedAsync(
        Guid schoolId,
        VehicleActor actor,
        string key,
        string fingerprint,
        CancellationToken ct
    )
    {
        var prior = await commandRequests.FindAsync(schoolId, actor.UserId, CommandNames.StateChange, key, ct);
        CommandFingerprint.RequireSameCommand(prior, fingerprint);
        if (prior is null)
        {
            return null;
        }

        return await stateChanges.FindAsync(schoolId, prior.RequestId, ct) ?? throw new ServiceUnavailableException();
    }
}
