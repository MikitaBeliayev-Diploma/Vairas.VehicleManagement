namespace Vairas.VehicleManagement.Integrations;

/// <summary>The reply of User Management to a status request.</summary>
internal sealed record UserStatusResponse(Guid UserId, bool Active);
