namespace Vairas.VehicleManagement.Business.Contracts;

public sealed record VehicleActor(Guid UserId, DateTimeOffset ValidUntil);
