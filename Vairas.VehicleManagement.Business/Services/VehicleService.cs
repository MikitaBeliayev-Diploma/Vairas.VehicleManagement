namespace Vairas.VehicleManagement.Business.Services;

/// <summary>
/// Commands and reads of vehicles. Every command follows the same order, and the order decides which error the
/// client sees: check the arguments, authorize the actor, return the saved result of a repeated command, check the
/// current state, change it, record the command.
/// </summary>
public sealed class VehicleService(
    IUnitOfWork unitOfWork,
    IVehicleRepository vehicles,
    IVehicleCommandJournal journal,
    IVehicleEditGuard editGuard,
    IVehicleAuthorizationService authorization,
    ICategoryCatalogue catalogue,
    TimeProvider clock
) : IVehicleService
{
    private const int MaxPageSize = 100;

    public async Task<VehicleListDto> ListVehiclesAsync(
        Guid schoolId,
        Guid? after,
        int limit,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        if (limit is < 1 or > MaxPageSize)
        {
            throw new BadRequestException();
        }

        if (after.HasValue)
        {
            VehicleCommandValidator.RequireId(after.Value);
        }

        actor = await authorization.AuthorizeAdministratorAsync(schoolId, null, actor, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        // One vehicle more than asked for tells whether another page follows.
        var found = await vehicles.ListPageAsync(schoolId, after, limit + 1, ct);
        var page = new List<VehicleDto>();
        foreach (var vehicle in found.Take(limit))
        {
            page.Add(await ToDtoAsync(vehicle, ct));
        }

        authorization.RequireValidSession(actor, await unitOfWork.GetDatabaseTimeAsync(ct));
        return new(page, found.Count > limit ? page[^1].VehicleId : null);
    }

    public async Task<VehicleDto> GetVehicleAsync(
        Guid schoolId,
        Guid vehicleId,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        VehicleCommandValidator.RequireId(vehicleId);
        actor = await authorization.AuthorizeAdministratorAsync(schoolId, null, actor, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var result = await ToDtoAsync(await FindVehicleAsync(schoolId, vehicleId, ct), ct);
        authorization.RequireValidSession(actor, await unitOfWork.GetDatabaseTimeAsync(ct));
        return result;
    }

    public async Task<VehicleMutationDto> CreateVehicleAsync(
        CreateVehicleCommand command,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        var key = VehicleCommandValidator.RequireIdempotencyKey(command.IdempotencyKey);
        VehicleCommandValidator.RequireId(command.BranchId);
        var categories = VehicleCommandValidator.NormalizeCategories(command.Categories, catalogue);
        VehicleCommandValidator.RequireVehicleDetails(command.ManufactureYear, command.Transmission, clock.GetUtcNow());
        command = command with
        {
            RegistrationCountryCode = VehicleCommandValidator.NormalizeCountryCode(command.RegistrationCountryCode),
            RegistrationNumber = VehicleCommandValidator.NormalizeRegistrationNumber(command.RegistrationNumber),
            Manufacturer = VehicleCommandValidator.NormalizeManufacturer(command.Manufacturer),
            Model = VehicleCommandValidator.NormalizeModel(command.Model),
            Categories = categories,
        };
        var fingerprint = CommandFingerprint.Compute(command);
        actor = await authorization.AuthorizeAdministratorAsync(command.SchoolId, command.BranchId, actor, ct);
        var context = new VehicleCommandContext(command.SchoolId, actor, key, CommandNames.CreateVehicle, fingerprint);

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedResultAsync(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        await EnsureRegistrationIsFreeAsync(
            command.SchoolId,
            command.RegistrationCountryCode,
            command.RegistrationNumber,
            null,
            ct
        );
        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        var vehicle = new Vehicle
        {
            VehicleId = Guid.NewGuid(),
            SchoolId = command.SchoolId,
            BranchId = command.BranchId,
            RegistrationCountryCode = command.RegistrationCountryCode,
            RegistrationNumber = command.RegistrationNumber,
            Manufacturer = command.Manufacturer,
            Model = command.Model,
            ManufactureYear = command.ManufactureYear,
            Transmission = command.Transmission,
            CreatedAt = now,
            UpdatedAt = now,
        };
        vehicles.Add(vehicle);
        foreach (var code in categories)
        {
            vehicles.AddCategory(NewCategory(vehicle, code));
        }

        return await CompleteAsync(transaction, context, vehicle, expectedRevision: null, ct);
    }

    public async Task<VehicleMutationDto> UpdateVehicleAsync(
        UpdateVehicleCommand command,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        var key = VehicleCommandValidator.RequireIdempotencyKey(command.IdempotencyKey);
        VehicleCommandValidator.RequireId(command.VehicleId);
        VehicleCommandValidator.RequireRevision(command.ExpectedRevision);
        VehicleCommandValidator.RequireVehicleDetails(command.ManufactureYear, command.Transmission, clock.GetUtcNow());
        command = command with
        {
            RegistrationCountryCode = VehicleCommandValidator.NormalizeCountryCode(command.RegistrationCountryCode),
            RegistrationNumber = VehicleCommandValidator.NormalizeRegistrationNumber(command.RegistrationNumber),
            Manufacturer = VehicleCommandValidator.NormalizeManufacturer(command.Manufacturer),
            Model = VehicleCommandValidator.NormalizeModel(command.Model),
        };
        var fingerprint = CommandFingerprint.Compute(command);
        actor = await authorization.AuthorizeAdministratorAsync(command.SchoolId, null, actor, ct);
        var context = new VehicleCommandContext(command.SchoolId, actor, key, CommandNames.UpdateVehicle, fingerprint);

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var vehicle = await FindVehicleAsync(command.SchoolId, command.VehicleId, ct);
        var saved = await journal.FindSavedResultAsync(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        await editGuard.EnsureNoStateChangeInProgressAsync(vehicle, ct);
        VehicleCommandValidator.RequireCurrentRevision(command.ExpectedRevision, vehicle.Revision);
        await EnsureRegistrationIsFreeAsync(
            command.SchoolId,
            command.RegistrationCountryCode,
            command.RegistrationNumber,
            command.VehicleId,
            ct
        );
        vehicle.ChangeDetails(
            command.RegistrationCountryCode,
            command.RegistrationNumber,
            command.Manufacturer,
            command.Model,
            command.ManufactureYear,
            command.Transmission,
            await unitOfWork.GetDatabaseTimeAsync(ct)
        );
        return await CompleteAsync(transaction, context, vehicle, command.ExpectedRevision, ct);
    }

    public async Task<VehicleMutationDto> ReplaceCategoriesAsync(
        ReplaceCategoriesCommand command,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        var key = VehicleCommandValidator.RequireIdempotencyKey(command.IdempotencyKey);
        VehicleCommandValidator.RequireId(command.VehicleId);
        VehicleCommandValidator.RequireRevision(command.ExpectedRevision);
        var categories = VehicleCommandValidator.NormalizeCategories(command.Categories, catalogue);
        command = command with { Categories = categories };
        var fingerprint = CommandFingerprint.Compute(command);
        actor = await authorization.AuthorizeAdministratorAsync(command.SchoolId, null, actor, ct);
        var context = new VehicleCommandContext(
            command.SchoolId,
            actor,
            key,
            CommandNames.ReplaceCategories,
            fingerprint
        );
        var saved = await FindSavedResultBeforeEditAsync(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var verified = await editGuard.RequireEditableAsync(command.SchoolId, command.VehicleId, actor, ct);

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var vehicle = await FindVehicleAsync(command.SchoolId, command.VehicleId, ct);
        saved = await journal.FindSavedResultAsync(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        await editGuard.EnsureUnchangedSinceVerifiedAsync(vehicle, verified, command.ExpectedRevision, ct);
        var current = await vehicles.ListCategoriesAsync(command.SchoolId, command.VehicleId, ct);
        foreach (var removed in current.Where(x => !categories.Contains(x.CategoryCode, StringComparer.Ordinal)))
        {
            vehicles.RemoveCategory(removed);
        }

        foreach (var code in categories.Except(current.Select(x => x.CategoryCode), StringComparer.Ordinal))
        {
            vehicles.AddCategory(NewCategory(vehicle, code));
        }

        vehicle.MarkChanged(await unitOfWork.GetDatabaseTimeAsync(ct));
        return await CompleteAsync(transaction, context, vehicle, command.ExpectedRevision, ct);
    }

    public async Task<VehicleMutationDto> ReplaceTeacherAssignmentsAsync(
        ReplaceTeacherAssignmentsCommand command,
        VehicleActor actor,
        CancellationToken ct
    )
    {
        var key = VehicleCommandValidator.RequireIdempotencyKey(command.IdempotencyKey);
        VehicleCommandValidator.RequireId(command.VehicleId);
        VehicleCommandValidator.RequireRevision(command.ExpectedRevision);
        command = command with { TeacherIds = VehicleCommandValidator.NormalizeTeacherIds(command.TeacherIds) };
        var fingerprint = CommandFingerprint.Compute(command);
        actor = await authorization.AuthorizeAdministratorAsync(command.SchoolId, null, actor, ct);
        var context = new VehicleCommandContext(
            command.SchoolId,
            actor,
            key,
            CommandNames.ReplaceTeacherAssignments,
            fingerprint
        );
        var saved = await FindSavedResultBeforeEditAsync(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var verified = await editGuard.RequireEditableAsync(command.SchoolId, command.VehicleId, actor, ct);
        // Each teacher is assigned under the school membership that is current right now.
        var memberships = new Dictionary<Guid, Guid>();
        foreach (var teacherId in command.TeacherIds)
        {
            var teacher = await authorization.AuthorizeTeacherAsync(
                command.SchoolId,
                verified.BranchId,
                actor.UserId,
                teacherId,
                ct
            );
            actor = actor.LimitedTo(teacher.ValidUntil);
            memberships.Add(teacherId, teacher.SchoolMembershipId);
        }

        context = context with { Actor = actor };

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var vehicle = await FindVehicleAsync(command.SchoolId, command.VehicleId, ct);
        saved = await journal.FindSavedResultAsync(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        await editGuard.EnsureUnchangedSinceVerifiedAsync(vehicle, verified, command.ExpectedRevision, ct);
        var current = await vehicles.ListTeacherAssignmentsAsync(command.SchoolId, command.VehicleId, ct);
        foreach (var removed in current.Where(x => !memberships.ContainsKey(x.TeacherId)))
        {
            vehicles.RemoveTeacherAssignment(removed);
        }

        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        foreach (var (teacherId, membershipId) in memberships)
        {
            var assignment = current.SingleOrDefault(x => x.TeacherId == teacherId);
            if (assignment is null)
            {
                vehicles.AddTeacherAssignment(
                    new TeacherAssignment
                    {
                        SchoolId = command.SchoolId,
                        VehicleId = command.VehicleId,
                        TeacherId = teacherId,
                        SchoolMembershipId = membershipId,
                        AssignedAt = now,
                    }
                );
            }
            else if (assignment.SchoolMembershipId != membershipId)
            {
                assignment.Rebind(membershipId, now);
            }
        }

        vehicle.MarkChanged(now);
        return await CompleteAsync(transaction, context, vehicle, command.ExpectedRevision, ct);
    }

    private static VehicleCategory NewCategory(Vehicle vehicle, string code)
    {
        return new()
        {
            SchoolId = vehicle.SchoolId,
            VehicleId = vehicle.VehicleId,
            CategoryCode = code,
        };
    }

    private async Task<Vehicle> FindVehicleAsync(Guid schoolId, Guid vehicleId, CancellationToken ct)
    {
        return await vehicles.FindAsync(schoolId, vehicleId, ct) ?? throw new NotFoundException();
    }

    private async Task<VehicleDto> ToDtoAsync(Vehicle vehicle, CancellationToken ct)
    {
        return vehicle.ToDto(
            await vehicles.ListCategoriesAsync(vehicle.SchoolId, vehicle.VehicleId, ct),
            await vehicles.ListTeacherAssignmentsAsync(vehicle.SchoolId, vehicle.VehicleId, ct)
        );
    }

    /// <summary>
    /// A repeated command gets its saved result even when the vehicle can no longer be edited, so the repetition is
    /// looked up before the vehicle is checked.
    /// </summary>
    private async Task<VehicleMutationDto?> FindSavedResultBeforeEditAsync(
        VehicleCommandContext context,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(context.SchoolId, write: false, ct);
        return await journal.FindSavedResultAsync(context, ct);
    }

    /// <summary>
    /// A registration is unique inside a school. The database enforces it with a unique index, but that would only
    /// fail at commit as a server error; all writers of one school are serialized, so checking first is reliable.
    /// </summary>
    private async Task EnsureRegistrationIsFreeAsync(
        Guid schoolId,
        string countryCode,
        string number,
        Guid? exceptVehicleId,
        CancellationToken ct
    )
    {
        var taken = await vehicles.FindByRegistrationAsync(schoolId, countryCode, number, ct);
        if (taken is not null && taken.VehicleId != exceptVehicleId)
        {
            throw new ConflictException(ErrorMessages.RegistrationAlreadyUsed);
        }
    }

    /// <summary>Records the command with its result and commits.</summary>
    private async Task<VehicleMutationDto> CompleteAsync(
        IUnitOfWorkTransaction transaction,
        VehicleCommandContext context,
        Vehicle vehicle,
        long? expectedRevision,
        CancellationToken ct
    )
    {
        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        authorization.RequireValidSession(context.Actor, now);
        // The result is built from the stored rows, so the changes are written first. Nobody else sees them until
        // the commit.
        await unitOfWork.SaveChangesAsync(ct);
        var result = new VehicleMutationDto(Guid.NewGuid(), await ToDtoAsync(vehicle, ct), Replayed: false);
        journal.Record(context, result, expectedRevision, now);
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }
}
