namespace Vairas.VehicleManagement.Integrations;

/// <summary>What this service reads from the profile User Management returns for the calling user.</summary>
internal sealed record SelfProfileResponse(Guid UserId, string Status);
