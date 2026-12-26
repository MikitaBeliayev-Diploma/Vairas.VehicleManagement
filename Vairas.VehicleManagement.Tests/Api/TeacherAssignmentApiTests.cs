namespace Vairas.VehicleManagement.Tests.Api;

/// <summary>Teacher assignments of a vehicle and the school membership each of them is bound to.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class TeacherAssignmentApiTests : IntegrationTestBase
{
    [SetUp]
    public void ConnectScheduling()
    {
        Env.SchedulingEnabled = true;
    }

    [Test]
    public async Task Assignments_bind_exact_membership_and_require_explicit_reassignment_after_rejoin()
    {
        var id = await CreateVehicleAsync();
        var teacher = Guid.NewGuid();
        var membership = Guid.NewGuid();
        Env.Dependencies.Memberships[teacher] = membership;
        var key = Guid.NewGuid().ToString("D");
        using var assigned = await ReplaceTeachersAsync(id, [teacher], key, 1);
        Assert.That(assigned.StatusCode, Is.EqualTo(HttpStatusCode.OK), await assigned.Content.ReadAsStringAsync());
        var body = (await assigned.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
        Assert.That(body.Resource.TeacherAssignments.Single().SchoolMembershipId, Is.EqualTo(membership));
        using var replay = await ReplaceTeachersAsync(id, [teacher], key, 1);
        Assert.That((await replay.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!.Replayed, Is.True);

        await FinishAsync(await ChangeAsync(id, StateChangeType.Reactivate));
        Assert.That(await EligibleAsync(id, teacher), Is.True);

        Env.Dependencies.Memberships[teacher] = Guid.NewGuid();
        Assert.That(await EligibleAsync(id, teacher), Is.False);
    }

    [Test]
    public async Task Assignment_replacement_updates_memberships_and_removes_only_requested_links()
    {
        var id = await CreateVehicleAsync();
        var teacher = Guid.NewGuid();
        using (var first = await ReplaceTeachersAsync(id, [teacher]))
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK), await first.Content.ReadAsStringAsync());
        }

        var next = Guid.NewGuid();
        Env.Dependencies.Memberships[teacher] = next;
        using var second = await ReplaceTeachersAsync(id, [teacher]);
        var rebound = (await second.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
        Assert.That(rebound.Resource.TeacherAssignments.Single().SchoolMembershipId, Is.EqualTo(next));

        using var third = await ReplaceTeachersAsync(id, []);
        var emptied = (await third.Content.ReadFromJsonAsync<MutationResponse>(StoredJson.Options))!;
        Assert.That(emptied.Resource.TeacherAssignments, Is.Empty);
        Assert.That(emptied.Resource.Revision, Is.EqualTo(4));
    }
}
