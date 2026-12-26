namespace Vairas.VehicleManagement.Controllers.VehicleOperations.Requests;

/// <summary>Request a durable planned status change with optimistic concurrency.</summary>
public sealed record StateChangeRequest(StateChangeType OperationType, long ExpectedVehicleRevision, string Reason);
