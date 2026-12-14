namespace Vairas.VehicleManagement.Integrations;

public interface IDependencyTransport
{
    Task<T> SendAsync<T>(string origin, string route, object? body, CancellationToken ct, string? userToken = null);
    Task<HttpResponseMessage> RequestAsync(
        string origin,
        string route,
        object? body,
        CancellationToken ct,
        string? userToken = null
    );
}
