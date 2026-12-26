namespace Vairas.VehicleManagement.Business.Events;

/// <summary>Body of the VehicleActivated event. The names and the order of the properties are part of the contract.</summary>
public sealed record VehicleActivatedPayload(Guid SchoolId, Guid BranchId, Guid VehicleId, DateTimeOffset EffectiveAt);
