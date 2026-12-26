namespace Vairas.VehicleManagement.Business.Services;

/// <summary>
/// The fingerprint of a command: a hash of what the caller asked for. It is stored with the idempotency record, and a
/// repeated key with another fingerprint is refused. The canonical form (names and order of the fields) is fixed:
/// changing it would make every stored fingerprint differ from a repetition of the same command.
/// </summary>
public static class CommandFingerprint
{
    private const int FormatVersion = 1;

    public static string Compute(CreateVehicleCommand command)
    {
        return Compute(
            CommandNames.CreateVehicle,
            command.SchoolId,
            null,
            new
            {
                command.BranchId,
                command.RegistrationCountryCode,
                command.RegistrationNumber,
                command.Manufacturer,
                command.Model,
                command.ManufactureYear,
                command.Transmission,
                command.Categories,
            }
        );
    }

    public static string Compute(UpdateVehicleCommand command)
    {
        return Compute(
            CommandNames.UpdateVehicle,
            command.SchoolId,
            command.VehicleId,
            new
            {
                command.ExpectedRevision,
                command.RegistrationCountryCode,
                command.RegistrationNumber,
                command.Manufacturer,
                command.Model,
                command.ManufactureYear,
                command.Transmission,
            }
        );
    }

    public static string Compute(ReplaceCategoriesCommand command)
    {
        return Compute(
            CommandNames.ReplaceCategories,
            command.SchoolId,
            command.VehicleId,
            new { command.ExpectedRevision, command.Categories }
        );
    }

    public static string Compute(ReplaceTeacherAssignmentsCommand command)
    {
        return Compute(
            CommandNames.ReplaceTeacherAssignments,
            command.SchoolId,
            command.VehicleId,
            new { command.ExpectedRevision, command.TeacherIds }
        );
    }

    public static string Compute(RequestStateChangeCommand command)
    {
        return Compute(
            CommandNames.StateChange,
            command.SchoolId,
            command.VehicleId,
            new
            {
                command.OperationType,
                command.ExpectedVehicleRevision,
                command.Reason,
            }
        );
    }

    /// <summary>A key that was already used must repeat the same command.</summary>
    public static void RequireSameCommand(CommandRequest? prior, string fingerprint)
    {
        if (prior is not null && prior.Fingerprint != fingerprint)
        {
            throw new ConflictException(ErrorMessages.IdempotencyKeyReused);
        }
    }

    private static string Compute(string command, Guid school, Guid? vehicle, object request)
    {
        var canonical = JsonSerializer.Serialize(
            new
            {
                version = FormatVersion,
                command,
                school,
                vehicle,
                request,
            },
            StoredJson.Options
        );
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
