namespace Vairas.VehicleManagement.Integrations;

/// <summary>
/// Base of the typed clients that call another Vairas service: sends JSON with a bearer token and turns every
/// transport failure into <see cref="ServiceUnavailableException"/>, so callers never see HTTP details.
/// </summary>
public abstract class DependencyClient(HttpClient http, IWorkloadTokenProvider tokens)
{
    /// <summary>
    /// Reads a resource. With <paramref name="userToken"/> the call is made as that user instead of as this service.
    /// </summary>
    protected Task<TResponse> GetAsync<TResponse>(
        string baseUrl,
        string path,
        CancellationToken ct,
        string? userToken = null
    )
    {
        return SendAndReadAsync<TResponse>(baseUrl, path, null, ct, userToken);
    }

    protected Task<TResponse> PostAsync<TResponse>(string baseUrl, string path, object body, CancellationToken ct)
    {
        return SendAndReadAsync<TResponse>(baseUrl, path, body, ct, null);
    }

    /// <summary>
    /// Sends a GET when there is no body and a POST with a JSON body otherwise, and returns the reply whatever its
    /// status. For calls where a status has a meaning of its own; the caller disposes the reply.
    /// </summary>
    protected async Task<HttpResponseMessage> SendAsync(
        string baseUrl,
        string path,
        object? body,
        CancellationToken ct,
        string? userToken = null
    )
    {
        try
        {
            using var request = new HttpRequestMessage(
                body is null ? HttpMethod.Get : HttpMethod.Post,
                new Uri(new Uri(baseUrl), path)
            );
            if (body is not null)
            {
                request.Content = JsonContent.Create(body, options: StoredJson.Options);
            }

            request.Headers.Authorization = new AuthenticationHeaderValue(
                SecurityConstants.BearerScheme,
                userToken ?? await tokens.GetAsync(ct)
            );
            return await http.SendAsync(request, ct);
        }
        catch (Exception e)
            when (e is HttpRequestException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new ServiceUnavailableException();
        }
    }

    /// <summary>Reads the JSON of a successful reply. Any other reply means the service cannot be relied on now.</summary>
    protected static async Task<TResponse> ReadAsync<TResponse>(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new ServiceUnavailableException();
        }

        try
        {
            return await response.Content.ReadFromJsonAsync<TResponse>(StoredJson.Options, ct)
                ?? throw new ServiceUnavailableException();
        }
        catch (JsonException)
        {
            throw new ServiceUnavailableException();
        }
    }

    private async Task<TResponse> SendAndReadAsync<TResponse>(
        string baseUrl,
        string path,
        object? body,
        CancellationToken ct,
        string? userToken
    )
    {
        using var response = await SendAsync(baseUrl, path, body, ct, userToken);
        // A missing resource is reported like a forbidden one, so the answer does not reveal which identifiers exist.
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
        {
            throw new ForbiddenException();
        }

        // A rejected user token means the user must sign in again. A rejected workload token is a fault of this
        // service and falls through to "unavailable".
        if (response.StatusCode == HttpStatusCode.Unauthorized && userToken is not null)
        {
            throw new UnauthorizedException(ErrorMessages.SessionInvalid);
        }

        return await ReadAsync<TResponse>(response, ct);
    }
}
