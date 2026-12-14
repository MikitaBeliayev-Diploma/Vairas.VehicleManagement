namespace Vairas.VehicleManagement.Business.Services;

/// <summary>
/// Checks and normalizes the arguments of the commands. A service calls these one by one, because the order of the
/// checks decides which error the client sees.
/// </summary>
public static class VehicleCommandValidator
{
    private const int MaxCategoriesPerVehicle = 32;
    private const int MaxTeachersPerVehicle = 100;
    private const char FirstPrintableAscii = '!';
    private const char LastPrintableAscii = '~';

    public static void RequireId(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new BadRequestException();
        }
    }

    public static void RequireRevision(long revision)
    {
        if (revision < 1)
        {
            throw new BadRequestException();
        }
    }

    /// <summary>The caller must have seen the current revision; otherwise somebody else changed the vehicle.</summary>
    public static void RequireCurrentRevision(long expected, long actual)
    {
        RequireRevision(expected);
        if (expected != actual)
        {
            throw new ConflictException(ErrorMessages.RevisionConflict);
        }
    }

    /// <summary>Trims the text; it must not be empty, longer than the limit or contain control characters.</summary>
    public static string NormalizeText(string? value, int maxLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > maxLength || text.Any(char.IsControl))
        {
            throw new BadRequestException();
        }

        return text;
    }

    public static string NormalizeCountryCode(string value)
    {
        var code = NormalizeText(value, VehicleMetadata.RegistrationCountryCodeLength).ToUpperInvariant();
        if (code.Length != VehicleMetadata.RegistrationCountryCodeLength || code.Any(c => c is < 'A' or > 'Z'))
        {
            throw new BadRequestException();
        }

        return code;
    }

    public static string NormalizeRegistrationNumber(string value)
    {
        return NormalizeText(value, VehicleMetadata.RegistrationNumberMaxLength).ToUpperInvariant();
    }

    public static string NormalizeManufacturer(string value)
    {
        return NormalizeText(value, VehicleMetadata.ManufacturerMaxLength);
    }

    public static string NormalizeModel(string value)
    {
        return NormalizeText(value, VehicleMetadata.ModelMaxLength);
    }

    public static string NormalizeCategoryCode(string value)
    {
        return NormalizeText(value, VehicleCategoryMetadata.CategoryCodeMaxLength).ToUpperInvariant();
    }

    public static string RequireIdempotencyKey(string value)
    {
        if (
            value is null
            || value.Length
                is < CommandRequestMetadata.IdempotencyKeyMinLength
                    or > CommandRequestMetadata.IdempotencyKeyMaxLength
            || value.Any(c => c is < FirstPrintableAscii or > LastPrintableAscii)
        )
        {
            throw new BadRequestException();
        }

        return value;
    }

    /// <summary>Upper-cased, sorted, distinct category codes that all exist in the catalogue.</summary>
    public static string[] NormalizeCategories(string[]? values, ICategoryCatalogue catalogue)
    {
        if (values is null || values.Length is < 1 or > MaxCategoriesPerVehicle)
        {
            throw new BadRequestException();
        }

        var codes = values.Select(NormalizeCategoryCode).Order(StringComparer.Ordinal).ToArray();
        if (codes.Distinct(StringComparer.Ordinal).Count() != codes.Length)
        {
            throw new BadRequestException();
        }

        if (codes.Any(code => !catalogue.Contains(code)))
        {
            throw new UnprocessableEntityException(ErrorMessages.CategoryNotSupported);
        }

        return codes;
    }

    /// <summary>Sorted, distinct, non-empty teacher identifiers; an empty list removes every assignment.</summary>
    public static Guid[] NormalizeTeacherIds(Guid[]? teacherIds)
    {
        if (
            teacherIds is null
            || teacherIds.Length > MaxTeachersPerVehicle
            || teacherIds.Distinct().Count() != teacherIds.Length
        )
        {
            throw new BadRequestException();
        }

        foreach (var teacherId in teacherIds)
        {
            RequireId(teacherId);
        }

        return teacherIds.Order().ToArray();
    }

    public static void RequireVehicleDetails(short manufactureYear, Transmission transmission, DateTimeOffset now)
    {
        if (
            manufactureYear < VehicleMetadata.EarliestManufactureYear
            || manufactureYear > now.Year + 1
            || !Enum.IsDefined(transmission)
        )
        {
            throw new BadRequestException();
        }
    }
}
