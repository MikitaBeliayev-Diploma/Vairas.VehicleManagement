namespace Vairas.VehicleManagement.Integrations;

public sealed class DependencyTransport(IHttpClientFactory clients, IWorkloadTokens tokens) : IDependencyTransport
{
    public async Task<HttpResponseMessage> RequestAsync(
        string origin,
        string route,
        object? body,
        CancellationToken ct,
        string? userToken = null
    )
    {
        try
        {
            using var request = new HttpRequestMessage(
                body is null ? HttpMethod.Get : HttpMethod.Post,
                new Uri(new Uri(origin), route)
            );
            if (body is not null)
            {
                request.Content = JsonContent.Create(body, options: StoredJson.Options);
            }

            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                userToken ?? await tokens.GetAsync(ct)
            );
            return await clients.CreateClient("dependencies").SendAsync(request, ct);
        }
        catch (Exception e)
            when (e is HttpRequestException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new ServiceUnavailableException();
        }
    }

    public async Task<T> SendAsync<T>(
        string origin,
        string route,
        object? body,
        CancellationToken ct,
        string? userToken = null
    )
    {
        using var response = await RequestAsync(origin, route, body, ct, userToken);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
        {
            throw new ForbiddenException();
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized && userToken is not null)
        {
            throw new UnauthorizedException(ErrorMessages.SessionInvalid);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new ServiceUnavailableException();
        }

        try
        {
            return await response.Content.ReadFromJsonAsync<T>(StoredJson.Options, ct)
                ?? throw new ServiceUnavailableException();
        }
        catch (JsonException)
        {
            throw new ServiceUnavailableException();
        }
    }
}
