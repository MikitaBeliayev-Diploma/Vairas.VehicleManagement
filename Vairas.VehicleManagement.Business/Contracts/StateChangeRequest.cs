namespace Vairas.VehicleManagement.Business.Contracts;

/// <summary>Request a durable planned status change with optimistic concurrency.</summary>
public sealed record StateChangeRequest(StateChangeType OperationType, long ExpectedVehicleRevision, string Reason);
