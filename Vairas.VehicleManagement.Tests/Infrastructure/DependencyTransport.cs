namespace Vairas.VehicleManagement.Tests.Infrastructure;

/// <summary>
/// Mocks of the outgoing HTTP transport for unit tests of one client: the test itself decides what the neighbour
/// service answers to each request.
/// </summary>
public static class DependencyTransport
{
    /// <summary>A transport that answers every request with what <paramref name="respond"/> returns.</summary>
    public static HttpMessageHandler Answering(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var transport = new Mock<HttpMessageHandler>();
        transport
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>()
            )
            .Returns<HttpRequestMessage, CancellationToken>((request, _) => Task.FromResult(respond(request)));
        return transport.Object;
    }

    /// <summary>A client factory that gives the same client for every name.</summary>
    public static IHttpClientFactory FactoryOf(HttpClient client)
    {
        var clients = new Mock<IHttpClientFactory>();
        clients.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(client);
        return clients.Object;
    }

    public static HttpResponseMessage Json(string body)
    {
        return new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}
