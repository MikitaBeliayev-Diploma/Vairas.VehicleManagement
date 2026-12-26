namespace Vairas.VehicleManagement.Business.Models;

/// <summary>
/// Whether the school, the branch and the assigned teacher still stand behind a vehicle, and the moment until which
/// that was confirmed.
/// </summary>
public sealed record SourceVerification(bool Allowed, DateTimeOffset ValidUntil);
