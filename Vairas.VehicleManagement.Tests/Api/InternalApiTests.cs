namespace Vairas.VehicleManagement.Tests.Api;

/// <summary>The internal route other services call with a workload token: who may call it and what it answers.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class InternalApiTests : IntegrationTestBase
{
    [Test]
    public async Task Real_JWT_audience_scope_and_client_allowlist_protect_internal_routes()
    {
        var created = await CreateVehicleWithReceiptAsync();
        var teacher = Guid.NewGuid();
        var path =
            $"/internal/v1/vehicles/{created.Resource.VehicleId}/eligibility?schoolId={Env.School}&branchId={Env.Branch}&teacherId={teacher}&category=B";
        using var user = await Send(HttpMethod.Get, path);
        Assert.That(user.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        using var scope = await Send(HttpMethod.Get, path, token: Env.Token(true, scope: "wrong"));
        Assert.That(scope.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        using var client = await Send(HttpMethod.Get, path, token: Env.Token(true, client: "unknown"));
        Assert.That(client.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        using var permitted = await Send(HttpMethod.Get, path, token: Env.Token(true));
        Assert.That(permitted.StatusCode, Is.EqualTo(HttpStatusCode.OK), await permitted.Content.ReadAsStringAsync());
        Assert.That(
            (await permitted.Content.ReadFromJsonAsync<VehicleEligibilityResponse>(StoredJson.Options))!.Eligible,
            Is.False
        );
        using var publicWorkload = await Send(HttpMethod.Get, Collection, token: Env.Token(true));
        Assert.That(publicWorkload.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        using var wrongAudience = await Send(HttpMethod.Get, Collection, token: Env.Token(audience: "other"));
        Assert.That(wrongAudience.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Eligibility_does_not_admit_pending_status_changes_or_inactive_users()
    {
        Env.SchedulingEnabled = true;
        var id = await CreateVehicleAsync();
        var teacher = Guid.NewGuid();
        using (var assigned = await ReplaceTeachersAsync(id, [teacher]))
        {
            Assert.That(assigned.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        Assert.That(await EligibleAsync(id, teacher), Is.True);

        Env.Dependencies.InactiveUsers.Add(teacher);
        Assert.That(await EligibleAsync(id, teacher), Is.False);

        Env.Dependencies.InactiveUsers.Clear();
        await ChangeAsync(id, StateChangeType.Deactivate);
        Assert.That(await EligibleAsync(id, teacher), Is.False);
    }
}
