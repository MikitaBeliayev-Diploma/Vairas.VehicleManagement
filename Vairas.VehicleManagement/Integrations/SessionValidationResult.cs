namespace Vairas.VehicleManagement.Integrations;

/// <summary>The reply of Authentication to a session check.</summary>
internal sealed record SessionValidationResult(bool Active, Guid IdentityId, Guid SessionId, DateTimeOffset ValidUntil);
