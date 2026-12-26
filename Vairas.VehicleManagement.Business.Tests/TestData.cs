namespace Vairas.VehicleManagement.Business.Tests;

/// <summary>
/// The only place where the tests create or change entities. Everything a test puts behind a repository mock comes
/// from here, so a change of an entity constructor is fixed in this file alone.
/// </summary>
public static class TestData
{
    public const string Reason = "Planned test change";
    public const string CorrelationId = "unit-correlation";
    public const string Fingerprint = "unit-fingerprint";

    private static readonly DateTimeOffset Created = new(2026, 11, 23, 10, 0, 0, TimeSpan.Zero);

    public static Vehicle Vehicle(
        Guid schoolId,
        Guid branchId,
        VehicleStatus status = VehicleStatus.Inactive,
        long revision = 1,
        Guid? vehicleId = null,
        string registrationNumber = "TEST 123",
        string model = "Model"
    )
    {
        return new()
        {
            VehicleId = vehicleId ?? Guid.NewGuid(),
            SchoolId = schoolId,
            BranchId = branchId,
            RegistrationCountryCode = "LT",
            RegistrationNumber = registrationNumber,
            Manufacturer = "Test",
            Model = model,
            ManufactureYear = 2020,
            Transmission = Transmission.Manual,
            Status = status,
            Revision = revision,
            CreatedAt = Created,
            UpdatedAt = Created,
        };
    }

    public static VehicleCategory Category(Vehicle vehicle, string code)
    {
        return new()
        {
            SchoolId = vehicle.SchoolId,
            VehicleId = vehicle.VehicleId,
            CategoryCode = code,
        };
    }

    public static TeacherAssignment Assignment(
        Vehicle vehicle,
        Guid teacherId,
        Guid schoolMembershipId,
        DateTimeOffset assignedAt
    )
    {
        return new()
        {
            SchoolId = vehicle.SchoolId,
            VehicleId = vehicle.VehicleId,
            TeacherId = teacherId,
            SchoolMembershipId = schoolMembershipId,
            AssignedAt = assignedAt,
        };
    }

    /// <summary>A state change of the vehicle as it is stored; it is due at <paramref name="at"/> unless told otherwise.</summary>
    public static StateChangeOperation StateChange(
        Vehicle vehicle,
        StateChangeType type,
        SagaStatus status,
        Guid actorUserId,
        DateTimeOffset at,
        Guid? operationId = null,
        Guid? blockId = null,
        Guid? blockOperationId = null,
        SagaStatus resumeStatus = SagaStatus.Pending,
        string? errorCode = null,
        int attempts = 0,
        long? expectedRevision = null,
        DateTimeOffset? nextAttemptAt = null,
        DateTimeOffset? leaseUntil = null
    )
    {
        return new()
        {
            OperationId = operationId ?? Guid.NewGuid(),
            SchoolId = vehicle.SchoolId,
            VehicleId = vehicle.VehicleId,
            ActorUserId = actorUserId,
            BranchId = vehicle.BranchId,
            OperationType = type,
            Status = status,
            ResumeStatus = resumeStatus,
            ExpectedVehicleRevision = expectedRevision ?? vehicle.Revision,
            Fingerprint = Fingerprint,
            Reason = Reason,
            CorrelationId = CorrelationId,
            BlockId = blockId,
            BlockOperationId = blockOperationId,
            ReleaseOperationId = Guid.NewGuid(),
            ErrorCode = errorCode,
            Attempts = attempts,
            NextAttemptAt = nextAttemptAt ?? at,
            LeaseToken = leaseUntil is null ? null : Guid.NewGuid(),
            LeaseUntil = leaseUntil,
            CreatedAt = at,
            UpdatedAt = at,
        };
    }

    /// <summary>Another worker takes the operation over.</summary>
    public static void Lease(StateChangeOperation operation, DateTimeOffset until)
    {
        operation.LeaseToken = Guid.NewGuid();
        operation.LeaseUntil = until;
    }

    public static CommandRequest CommandRequest(
        Guid schoolId,
        Guid actorUserId,
        string commandName,
        string idempotencyKey,
        string fingerprint,
        Guid vehicleId,
        string? responseJson,
        Guid? requestId = null
    )
    {
        return new()
        {
            RequestId = requestId ?? Guid.NewGuid(),
            SchoolId = schoolId,
            ActorUserId = actorUserId,
            CommandName = commandName,
            IdempotencyKey = idempotencyKey,
            Fingerprint = fingerprint,
            VehicleId = vehicleId,
            ResponseJson = responseJson,
            CreatedAt = Created,
        };
    }

    /// <summary>The same idempotency record with another saved response, as a different version would have written it.</summary>
    public static CommandRequest WithResponse(CommandRequest request, string responseJson)
    {
        return CommandRequest(
            request.SchoolId,
            request.ActorUserId,
            request.CommandName,
            request.IdempotencyKey,
            request.Fingerprint,
            request.VehicleId,
            responseJson,
            request.RequestId
        );
    }

    /// <summary>An unpublished outbox message that is due at <paramref name="at"/> unless told otherwise.</summary>
    public static OutboxMessage OutboxMessage(
        Guid schoolId,
        DateTimeOffset at,
        int attempts = 0,
        DateTimeOffset? nextAttemptAt = null,
        DateTimeOffset? leaseUntil = null,
        DateTimeOffset? publishedAt = null
    )
    {
        return new()
        {
            MessageId = Guid.NewGuid(),
            SchoolId = schoolId,
            VehicleId = Guid.NewGuid(),
            AggregateVersion = 2,
            EventType = VehicleEventTypes.VehicleActivated,
            PayloadJson = "{}",
            CorrelationId = CorrelationId,
            OccurredAt = at,
            NextAttemptAt = nextAttemptAt ?? at,
            LeaseToken = leaseUntil is null ? null : Guid.NewGuid(),
            LeaseUntil = leaseUntil,
            Attempts = attempts,
            PublishedAt = publishedAt,
        };
    }

    /// <summary>Another worker takes the message over.</summary>
    public static void Lease(OutboxMessage message, DateTimeOffset until)
    {
        message.LeaseToken = Guid.NewGuid();
        message.LeaseUntil = until;
    }

    /// <summary>A valid command as a client sends it: not normalized yet.</summary>
    public static CreateVehicleCommand CreateCommand(Guid schoolId, Guid branchId, string key = "create-key-01")
    {
        return new()
        {
            SchoolId = schoolId,
            IdempotencyKey = key,
            BranchId = branchId,
            RegistrationCountryCode = "lt",
            RegistrationNumber = " test 123 ",
            Manufacturer = "Test",
            Model = "Model",
            ManufactureYear = 2020,
            Transmission = Transmission.Manual,
            Categories = ["b"],
        };
    }

    public static UpdateVehicleCommand UpdateCommand(
        Guid schoolId,
        Guid vehicleId,
        long expectedRevision,
        string key = "update-key-01"
    )
    {
        return new()
        {
            SchoolId = schoolId,
            VehicleId = vehicleId,
            IdempotencyKey = key,
            ExpectedRevision = expectedRevision,
            RegistrationCountryCode = "LT",
            RegistrationNumber = "NEXT123",
            Manufacturer = "Factory",
            Model = "Next",
            ManufactureYear = 2021,
            Transmission = Transmission.Automatic,
        };
    }

    public static ReplaceCategoriesCommand CategoriesCommand(
        Guid schoolId,
        Guid vehicleId,
        long expectedRevision,
        string[] categories,
        string key = "category-key-01"
    )
    {
        return new()
        {
            SchoolId = schoolId,
            VehicleId = vehicleId,
            IdempotencyKey = key,
            ExpectedRevision = expectedRevision,
            Categories = categories,
        };
    }

    public static ReplaceTeacherAssignmentsCommand TeachersCommand(
        Guid schoolId,
        Guid vehicleId,
        long expectedRevision,
        Guid[] teacherIds,
        string key = "teacher-key-01"
    )
    {
        return new()
        {
            SchoolId = schoolId,
            VehicleId = vehicleId,
            IdempotencyKey = key,
            ExpectedRevision = expectedRevision,
            TeacherIds = teacherIds,
        };
    }

    public static RequestStateChangeCommand StateChangeCommand(
        Guid schoolId,
        Guid vehicleId,
        StateChangeType type,
        long expectedRevision,
        string key = "state-key-01"
    )
    {
        return new()
        {
            SchoolId = schoolId,
            VehicleId = vehicleId,
            IdempotencyKey = key,
            OperationType = type,
            ExpectedVehicleRevision = expectedRevision,
            Reason = Reason,
            CorrelationId = CorrelationId,
        };
    }
}
