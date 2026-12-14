namespace Vairas.VehicleManagement.Controllers.Vehicles.Responses;

/// <summary>Bounded vehicle page with an exclusive UUID cursor.</summary>
public sealed record VehicleListResponse(IReadOnlyList<VehicleResponse> Items, Guid? NextCursor);
