namespace Vairas.VehicleManagement.Domain.Entities;

public sealed class Vehicle
{
    public required Guid VehicleId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid BranchId { get; init; }
    public string RegistrationCountryCode { get; set; } = "";
    public string RegistrationNumber { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public string Model { get; set; } = "";
    public short ManufactureYear { get; set; }
    public Transmission Transmission { get; set; }
    public VehicleStatus Status { get; set; } = VehicleStatus.Inactive;
    public long Revision { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Replaces the descriptive fields and moves the vehicle to its next revision.</summary>
    public void ChangeDetails(
        string registrationCountryCode,
        string registrationNumber,
        string manufacturer,
        string model,
        short manufactureYear,
        Transmission transmission,
        DateTimeOffset changedAt
    )
    {
        RegistrationCountryCode = registrationCountryCode;
        RegistrationNumber = registrationNumber;
        Manufacturer = manufacturer;
        Model = model;
        ManufactureYear = manufactureYear;
        Transmission = transmission;
        MarkChanged(changedAt);
    }

    /// <summary>Makes the vehicle active or inactive and moves it to its next revision.</summary>
    public void ChangeStatus(VehicleStatus status, DateTimeOffset changedAt)
    {
        Status = status;
        MarkChanged(changedAt);
    }

    /// <summary>
    /// Moves the vehicle to its next revision. Also used when its categories or teacher assignments change: they are
    /// stored in their own rows, but for a client they are part of the vehicle.
    /// </summary>
    public void MarkChanged(DateTimeOffset changedAt)
    {
        Revision++;
        UpdatedAt = changedAt;
    }
}
