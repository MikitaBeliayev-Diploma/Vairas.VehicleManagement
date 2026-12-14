namespace Vairas.VehicleManagement.Business.Contracts;

public sealed record ProfileBinding(string Kind, Guid ProfileId, Guid UserId, bool Active);
