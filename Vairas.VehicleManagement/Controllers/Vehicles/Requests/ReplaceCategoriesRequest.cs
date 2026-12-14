namespace Vairas.VehicleManagement.Controllers.Vehicles.Requests;

/// <summary>Replace supported categories while the vehicle is safely outside operation.</summary>
public sealed record ReplaceCategoriesRequest(long ExpectedRevision, string[] Categories);
