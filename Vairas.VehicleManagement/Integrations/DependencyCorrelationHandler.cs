namespace Vairas.VehicleManagement.Integrations;

/// <summary>Propagates the normalized current request ID, including OAuth token requests.</summary>
public sealed class DependencyCorrelationHandler(IHttpContextAccessor contexts) : DelegatingHandler
{
    /// <summary>
    /// Outside a request, a state change is continued under the correlation ID stored with it; the business layer
    /// puts that ID into the baggage of the current activity under this name.
    /// </summary>
    private const string CorrelationIdBaggage = "correlationId";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // Factory handlers are pooled; resolve the current context only when sending.
        // Replace stale request headers without modifying shared DefaultRequestHeaders.
        request.Headers.Remove(ApiConstants.CorrelationIdHeader);
        if (contexts.HttpContext is { } context)
        {
            request.Headers.TryAddWithoutValidation(
                ApiConstants.CorrelationIdHeader,
                CorrelationMiddleware.GetId(context)
            );
        }
        else if (Activity.Current?.GetBaggageItem(CorrelationIdBaggage) is string correlation)
        {
            request.Headers.TryAddWithoutValidation(ApiConstants.CorrelationIdHeader, correlation);
        }

        return base.SendAsync(request, ct);
    }
}
