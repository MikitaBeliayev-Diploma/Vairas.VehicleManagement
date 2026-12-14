using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using Vairas.VehicleManagement.Business;
using Vairas.VehicleManagement.Domain;

namespace Vairas.VehicleManagement.Tests;

/// <summary>
/// Formats that outlive a deployment: the fingerprint of a command and the saved response are stored for idempotent
/// retries, and the event payload is read by other services. A row written by an earlier version must still match.
/// </summary>
[TestFixture, Category("Unit")]
public sealed class PersistedFormatTests
{
    private const string Reason = "Planned test change";

    private readonly Guid school = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid branch = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly Guid admin = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private readonly Guid teacher = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private readonly Guid membership = Guid.Parse("55555555-5555-5555-5555-555555555555");

    private FixedClock clock = null!;
    private MemoryStore store = null!;
    private TestAuthority authority = null!;
    private VehicleService service = null!;
    private StateChangeProcessor processor = null!;

    private VehicleActor Actor => new(admin, clock.Now.AddMinutes(1));

    [SetUp]
    public void Setup()
    {
        clock = new();
        store = new(clock);
        authority = new(clock);
        authority.Memberships[teacher] = membership;
        var users = new TestUsers();
        var gate = new TestGate();
        service = new(store, authority, users, new TestCatalogue(), gate, clock);
        processor = new(store, gate, authority, users, new TestCatalogue(), clock);
    }

    [Test]
    public async Task Command_fingerprints_keep_their_canonical_form()
    {
        var vehicle = (await CreateAsync()).Resource.VehicleId;
        await service.UpdateAsync(
            school,
            vehicle,
            "update-key-01",
            new(1, "lt", " next123 ", " Factory ", " Next ", 2021, Transmission.Automatic),
            Actor,
            default
        );
        await service.CategoriesAsync(school, vehicle, "category-key-01", new(2, ["be", "b"]), Actor, default);
        await service.TeachersAsync(school, vehicle, "teacher-key-01", new(3, [teacher]), Actor, default);
        await service.RequestStateAsync(
            school,
            vehicle,
            "state-key-01",
            new(StateChangeType.Reactivate, 4, " " + Reason + " "),
            Actor,
            "unit-correlation",
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(
                Fingerprint("CreateVehicle"),
                Is.EqualTo(
                    Hash(
                        $$$"""{"version":1,"command":"CreateVehicle","school":"{{{school}}}","vehicle":null,"request":{"branchId":"{{{branch}}}","registrationCountryCode":"LT","registrationNumber":"TEST 123","manufacturer":"Test","model":"Model","manufactureYear":2020,"transmission":"Manual","categories":["B"]}}"""
                    )
                )
            );
            Assert.That(
                Fingerprint("UpdateVehicle"),
                Is.EqualTo(
                    Hash(
                        $$$"""{"version":1,"command":"UpdateVehicle","school":"{{{school}}}","vehicle":"{{{vehicle}}}","request":{"expectedRevision":1,"registrationCountryCode":"LT","registrationNumber":"NEXT123","manufacturer":"Factory","model":"Next","manufactureYear":2021,"transmission":"Automatic"}}"""
                    )
                )
            );
            Assert.That(
                Fingerprint("ReplaceCategories"),
                Is.EqualTo(
                    Hash(
                        $$$"""{"version":1,"command":"ReplaceCategories","school":"{{{school}}}","vehicle":"{{{vehicle}}}","request":{"expectedRevision":2,"categories":["B","BE"]}}"""
                    )
                )
            );
            Assert.That(
                Fingerprint("ReplaceTeacherAssignments"),
                Is.EqualTo(
                    Hash(
                        $$$"""{"version":1,"command":"ReplaceTeacherAssignments","school":"{{{school}}}","vehicle":"{{{vehicle}}}","request":{"expectedRevision":3,"teacherIds":["{{{teacher}}}"]}}"""
                    )
                )
            );
            Assert.That(
                Fingerprint("StateChange"),
                Is.EqualTo(
                    Hash(
                        $$$"""{"version":1,"command":"StateChange","school":"{{{school}}}","vehicle":"{{{vehicle}}}","request":{"operationType":"Reactivate","expectedVehicleRevision":4,"reason":"{{{Reason}}}"}}"""
                    )
                )
            );
        });
    }

    [Test]
    public async Task Saved_command_response_keeps_its_json()
    {
        var vehicle = (await CreateAsync()).Resource.VehicleId;
        var assigned = await service.TeachersAsync(
            school,
            vehicle,
            "teacher-key-01",
            new(1, [teacher]),
            Actor,
            default
        );
        var saved = store
            .Rows.OfType<CommandRequest>()
            .Single(x => x.CommandName == "ReplaceTeacherAssignments")
            .ResponseJson;

        Assert.That(
            saved,
            Is.EqualTo(
                $$$"""{"operationId":"{{{assigned.OperationId}}}","resource":{"vehicleId":"{{{vehicle}}}","schoolId":"{{{school}}}","branchId":"{{{branch}}}","registrationCountryCode":"LT","registrationNumber":"TEST 123","manufacturer":"Test","model":"Model","manufactureYear":2020,"transmission":"Manual","status":"Inactive","revision":2,"categories":["B"],"teacherAssignments":[{"teacherId":"{{{teacher}}}","schoolMembershipId":"{{{membership}}}","assignedAt":"2026-11-24T10:00:00+00:00"}]},"replayed":false}"""
            )
        );
    }

    [Test]
    public async Task Saved_command_response_of_an_earlier_version_is_replayed()
    {
        var vehicle = (await CreateAsync()).Resource.VehicleId;
        var row = store.Rows.OfType<CommandRequest>().Single();
        row.ResponseJson =
            $$$"""{"operationId":"{{{row.RequestId}}}","resource":{"vehicleId":"{{{vehicle}}}","schoolId":"{{{school}}}","branchId":"{{{branch}}}","registrationCountryCode":"LT","registrationNumber":"OLD 1","manufacturer":"Old","model":"Stored","manufactureYear":2019,"transmission":"Automatic","status":"Inactive","revision":1,"categories":["B","BE"],"teacherAssignments":[{"teacherId":"{{{teacher}}}","schoolMembershipId":"{{{membership}}}","assignedAt":"2026-11-20T08:30:00+00:00"}]},"replayed":false}""";

        var replay = await CreateAsync();

        Assert.Multiple(() =>
        {
            Assert.That(replay.Replayed, Is.True);
            Assert.That(replay.OperationId, Is.EqualTo(row.RequestId));
            Assert.That(replay.Resource.RegistrationNumber, Is.EqualTo("OLD 1"));
            Assert.That(replay.Resource.Model, Is.EqualTo("Stored"));
            Assert.That(replay.Resource.ManufactureYear, Is.EqualTo((short)2019));
            Assert.That(replay.Resource.Transmission, Is.EqualTo(Transmission.Automatic));
            Assert.That(replay.Resource.Categories, Is.EqualTo(new[] { "B", "BE" }));
            Assert.That(replay.Resource.TeacherAssignments.Single().SchoolMembershipId, Is.EqualTo(membership));
            Assert.That(
                replay.Resource.TeacherAssignments.Single().AssignedAt,
                Is.EqualTo(new DateTimeOffset(2026, 11, 20, 8, 30, 0, TimeSpan.Zero))
            );
        });
    }

    [Test]
    public async Task Vehicle_events_keep_their_payload_json()
    {
        var vehicle = (await CreateAsync()).Resource.VehicleId;
        await ChangeAsync(vehicle, StateChangeType.Reactivate, 1, "activate-key-01");
        await ChangeAsync(vehicle, StateChangeType.Deactivate, 2, "deactivate-key-01");

        var activated = store.Rows.OfType<OutboxMessage>().Single(x => x.EventType == "VehicleActivated");
        var deactivated = store.Rows.OfType<OutboxMessage>().Single(x => x.EventType == "VehicleDeactivated");

        Assert.Multiple(() =>
        {
            Assert.That(
                activated.PayloadJson,
                Is.EqualTo(
                    $$$"""{"schoolId":"{{{school}}}","branchId":"{{{branch}}}","vehicleId":"{{{vehicle}}}","effectiveAt":"{{{Stamp(activated.OccurredAt)}}}"}"""
                )
            );
            Assert.That(
                deactivated.PayloadJson,
                Is.EqualTo(
                    $$$"""{"schoolId":"{{{school}}}","branchId":"{{{branch}}}","vehicleId":"{{{vehicle}}}","effectiveAt":"{{{Stamp(deactivated.OccurredAt)}}}","reason":"{{{Reason}}}"}"""
                )
            );
            Assert.That(activated.AggregateVersion, Is.EqualTo(2));
            Assert.That(deactivated.AggregateVersion, Is.EqualTo(3));
            Assert.That(activated.CorrelationId, Is.EqualTo("unit-correlation"));
        });
    }

    private Task<MutationResponse> CreateAsync()
    {
        return service.CreateAsync(
            school,
            "create-key-01",
            new(branch, "lt", " test 123 ", "Test", "Model", 2020, Transmission.Manual, ["b"]),
            Actor,
            default
        );
    }

    private async Task ChangeAsync(Guid vehicle, StateChangeType type, long revision, string key)
    {
        var operation = await service.RequestStateAsync(
            school,
            vehicle,
            key,
            new(type, revision, Reason),
            Actor,
            "unit-correlation",
            default
        );
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var status = store.Rows.OfType<StateChangeOperation>().Single(x => x.OperationId == operation.OperationId);
            if (VehicleRules.Terminal(status.Status))
            {
                return;
            }

            clock.Now = clock.Now.AddSeconds(310);
            await processor.ProcessAsync(new(school, operation.OperationId), default);
        }

        Assert.Fail("The state change did not finish.");
    }

    private string Fingerprint(string command)
    {
        return store.Rows.OfType<CommandRequest>().Single(x => x.CommandName == command).Fingerprint;
    }

    private static string Hash(string canonicalJson)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson)));
    }

    private static string Stamp(DateTimeOffset value)
    {
        return value.ToString("yyyy-MM-dd'T'HH:mm:sszzz");
    }
}
