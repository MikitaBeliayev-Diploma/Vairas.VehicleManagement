namespace Vairas.VehicleManagement.Business.Models;

/// <summary>The administrator who acts and the moment until which the session and the rights were confirmed.</summary>
public sealed record VehicleActor(Guid UserId, DateTimeOffset ValidUntil)
{
    /// <summary>The same actor, trusted no longer than the given moment.</summary>
    public VehicleActor LimitedTo(DateTimeOffset validUntil)
    {
        return validUntil < ValidUntil ? this with { ValidUntil = validUntil } : this;
    }
}
