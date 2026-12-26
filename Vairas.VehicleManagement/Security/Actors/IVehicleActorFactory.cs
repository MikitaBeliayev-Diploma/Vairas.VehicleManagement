namespace Vairas.VehicleManagement.Security.Actors;

public interface IVehicleActorFactory
{
    Task<VehicleActor> CreateAsync(HttpContext http, CancellationToken ct);
}
