namespace Vairas.VehicleManagement.Security.Authorization;

public sealed record VehicleEntryRequirement(string? Scope = null) : IAuthorizationRequirement;
