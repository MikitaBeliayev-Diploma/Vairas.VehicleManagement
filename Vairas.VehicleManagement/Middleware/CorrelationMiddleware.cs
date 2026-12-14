namespace Vairas.VehicleManagement.Middleware;

public sealed class CorrelationMiddleware(RequestDelegate next)
{
    /// <summary>Under this name the ID is kept for the request and written to the log scope.</summary>
    public const string ItemKey = "CorrelationId";

    private const string NoStore = "no-store";

    public static string GetId(HttpContext http)
    {
        return (string?)http.Items[ItemKey] ?? http.TraceIdentifier;
    }

    public async Task InvokeAsync(HttpContext http, ILogger<CorrelationMiddleware> logger)
    {
        var supplied = http.Request.Headers[ApiConstants.CorrelationIdHeader].ToString();
        var id =
            supplied.Length is > 0 and <= 128
            && supplied.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')
                ? supplied
                : Guid.NewGuid().ToString("D");
        http.Items[ItemKey] = id;
        http.Response.Headers[ApiConstants.CorrelationIdHeader] = id;
        http.Response.Headers.CacheControl = NoStore;
        // Later steps, the exception handler among them, clear or replace response headers, so both are set again
        // just before the response starts.
        http.Response.OnStarting(() =>
        {
            http.Response.Headers[ApiConstants.CorrelationIdHeader] = id;
            http.Response.Headers.CacheControl = NoStore;
            return Task.CompletedTask;
        });
        using (logger.BeginScope(new Dictionary<string, object> { [ItemKey] = id }))
        {
            await next(http);
        }
    }
}
