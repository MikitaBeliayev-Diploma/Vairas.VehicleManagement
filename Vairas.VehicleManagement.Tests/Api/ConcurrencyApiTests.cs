namespace Vairas.VehicleManagement.Tests.Api;

/// <summary>Requests that arrive at the same moment: one of them wins, the others see its result.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class ConcurrencyApiTests : IntegrationTestBase
{
    [Test]
    public async Task Concurrent_same_idempotency_key_creates_one_vehicle()
    {
        var request = NewVehicleRequest();
        var key = Guid.NewGuid().ToString("D");
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => Send(HttpMethod.Post, Collection, request, key))
        );
        try
        {
            Assert.That(responses.Count(x => x.StatusCode == HttpStatusCode.Created), Is.EqualTo(1));
            Assert.That(responses.Count(x => x.StatusCode == HttpStatusCode.OK), Is.EqualTo(4));
            var ids = new HashSet<Guid>();
            foreach (var response in responses)
            {
                ids.Add(
                    (await response.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!.Resource.VehicleId
                );
            }

            Assert.That(ids.Count, Is.EqualTo(1));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Test]
    public async Task Concurrent_revision_updates_commit_once()
    {
        var created = await CreateVehicleWithReceiptAsync();
        var requests = new[] { "First", "Second" }.Select(model =>
            Send(
                HttpMethod.Patch,
                $"{Collection}/{created.Resource.VehicleId}",
                new UpdateVehicleRequest(
                    1,
                    "LT",
                    created.Resource.RegistrationNumber,
                    "Test",
                    model,
                    2020,
                    Transmission.Manual
                ),
                Guid.NewGuid().ToString("D")
            )
        );
        var responses = await Task.WhenAll(requests);
        try
        {
            Assert.That(
                responses.Select(x => x.StatusCode),
                Is.EquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict })
            );
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }
}
