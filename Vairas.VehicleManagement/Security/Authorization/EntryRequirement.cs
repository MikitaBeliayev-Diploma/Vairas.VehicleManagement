namespace Vairas.VehicleManagement.Security.Authorization;

public sealed record EntryRequirement(string? Scope = null) : IAuthorizationRequirement;
