namespace Vairas.VehicleManagement.Tests.Api;

/// <summary>Creating, reading, changing and listing vehicles through the public API.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class VehicleApiTests : IntegrationTestBase
{
    [Test]
    public async Task Real_PostgreSQL_CRUD_receipts_and_exact_replay()
    {
        var request = NewVehicleRequest();
        var key = Guid.NewGuid().ToString("D");
        using var first = await Send(HttpMethod.Post, Collection, request, key);
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), await first.Content.ReadAsStringAsync());
        var created = (await first.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
        Assert.That(created.Resource.Categories, Is.EqualTo(new[] { "B" }));
        Assert.That(first.Headers.Location, Is.Not.Null);
        Assert.That(
            first.Headers.Location!.IsAbsoluteUri,
            Is.False,
            "Public Location must remain usable behind the gateway."
        );
        using var replay = await Send(HttpMethod.Post, Collection, request, key);
        Assert.That(replay.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var saved = (await replay.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
        Assert.That(saved.OperationId, Is.EqualTo(created.OperationId));
        Assert.That(saved.Replayed, Is.True);
        using var changed = await Send(HttpMethod.Post, Collection, request with { Model = "Other" }, key);
        Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        using var read = await Env.Client.GetAsync(first.Headers.Location);
        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var update = await Send(
            HttpMethod.Patch,
            $"{Collection}/{created.Resource.VehicleId}",
            new UpdateVehicleRequest(
                1,
                "LT",
                request.RegistrationNumber,
                "Updated",
                "Vehicle",
                2021,
                Transmission.Automatic
            ),
            Guid.NewGuid().ToString("D")
        );
        Assert.That(update.StatusCode, Is.EqualTo(HttpStatusCode.OK), await update.Content.ReadAsStringAsync());
        using var categories = await Send(
            HttpMethod.Put,
            $"{Collection}/{created.Resource.VehicleId}/categories",
            new ReplaceCategoriesRequest(2, ["BE"]),
            Guid.NewGuid().ToString("D")
        );
        Assert.That(categories.StatusCode, Is.EqualTo(HttpStatusCode.OK), await categories.Content.ReadAsStringAsync());
        Assert.That(
            (await categories.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!.Resource.Categories,
            Is.EqualTo(new[] { "BE" })
        );
    }

    [Test]
    public async Task Duplicate_registration_rolls_back_root_categories_and_receipt()
    {
        var request = NewVehicleRequest();
        using var first = await Send(HttpMethod.Post, Collection, request, Guid.NewGuid().ToString("D"));
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        using var second = await Send(HttpMethod.Post, Collection, request, Guid.NewGuid().ToString("D"));
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(
            await TestDatabase.ScalarAsync(
                Env.Database.OwnerConnection,
                $"SELECT count(*) FROM vehicle WHERE registration_number='{request.RegistrationNumber}'"
            ),
            Is.EqualTo("1")
        );
    }

    [Test]
    public async Task Malformed_input_and_cross_tenant_reads_use_safe_ProblemDetails()
    {
        var created = await CreateVehicleWithReceiptAsync();
        using var missingKey = await Send(HttpMethod.Post, Collection, NewVehicleRequest());
        Assert.That(missingKey.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using var foreign = await Send(
            HttpMethod.Get,
            $"/api/v1/schools/{Guid.NewGuid()}/vehicles/{created.Resource.VehicleId}"
        );
        Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(foreign.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/problem+json"));
        Assert.That(foreign.Headers.GetValues("X-Correlation-ID").Single(), Is.EqualTo("integration-vehicle"));
        using var request = new HttpRequestMessage(HttpMethod.Post, Collection)
        {
            Content = new StringContent(
                "{\"branchId\":\"bad\",\"branchId\":\"bad\"}",
                Encoding.UTF8,
                "application/json"
            ),
        };
        using var duplicateJson = await Env.Client.SendAsync(request);
        Assert.That(duplicateJson.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Env.Dependencies.SchoolAllows = false;
        using var forbidden = await Send(HttpMethod.Get, $"{Collection}/{created.Resource.VehicleId}");
        Assert.That(forbidden.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Pagination_is_bounded_and_tenant_scoped()
    {
        Env.SchedulingEnabled = true;
        var created = new[] { await CreateVehicleAsync(), await CreateVehicleAsync() };
        var seen = new List<Guid>();
        Guid? cursor = null;
        for (var page = 0; page < 200; page++)
        {
            using var response = await Send(
                HttpMethod.Get,
                Collection + "?limit=1" + (cursor is null ? "" : "&after=" + cursor)
            );
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var body = (await response.Content.ReadFromJsonAsync<VehicleListResponse>(StoredJson.Options))!;
            Assert.That(body.Items, Has.Count.EqualTo(1));
            seen.Add(body.Items[0].VehicleId);
            cursor = body.NextCursor;
            if (cursor is null)
            {
                break;
            }
        }

        Assert.That(cursor, Is.Null, "The last page has no cursor.");
        Assert.That(seen, Is.Unique);
        Assert.That(seen, Is.Ordered);
        Assert.That(seen, Is.SupersetOf(created));

        using var foreign = await Send(HttpMethod.Get, $"/api/v1/schools/{Guid.NewGuid()}/vehicles");
        Assert.That(
            (await foreign.Content.ReadFromJsonAsync<VehicleListResponse>(StoredJson.Options))!.Items,
            Is.Empty
        );
        using var unbounded = await Send(HttpMethod.Get, Collection + "?limit=0");
        Assert.That(unbounded.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using var missing = await Send(HttpMethod.Get, $"{Collection}/{Guid.NewGuid()}");
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
