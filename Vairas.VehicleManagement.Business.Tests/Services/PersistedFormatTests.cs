namespace Vairas.VehicleManagement.Business.Tests.Services;

/// <summary>
/// Formats that outlive a deployment: the fingerprint of a command and the saved response are stored for idempotent
/// retries, and the event payload is read by other services. A row written by an earlier version must still match.
/// </summary>
[TestFixture, Category("Unit")]
public sealed class PersistedFormatTests : BusinessTestBase
{
    private const string Reason = "Planned test change";

    private readonly Guid school = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid branch = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly Guid admin = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private readonly Guid teacher = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private readonly Guid membership = Guid.Parse("55555555-5555-5555-5555-555555555555");

    [SetUp]
    public void UseFixedIdentifiers()
    {
        (School, Branch, Admin, Teacher) = (school, branch, admin, teacher);
        Memberships[teacher] = membership;
    }

    [Test]
    public async Task Command_fingerprints_keep_their_canonical_form()
    {
        var vehicle = (await CreateAsync()).Resource.VehicleId;
        await Service.UpdateVehicleAsync(
            TestData.UpdateCommand(school, vehicle, 1) with
            {
                RegistrationCountryCode = "lt",
                RegistrationNumber = " next123 ",
                Manufacturer = " Factory ",
                Model = " Next ",
            },
            Actor,
            default
        );
        await Service.ReplaceCategoriesAsync(
            TestData.CategoriesCommand(school, vehicle, 2, ["be", "b"]),
            Actor,
            default
        );
        await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(school, vehicle, 3, [teacher]),
            Actor,
            default
        );
        await StateChangeService.RequestStateChangeAsync(
            TestData.StateChangeCommand(school, vehicle, StateChangeType.Reactivate, 4) with
            {
                Reason = " " + Reason + " ",
            },
            Actor,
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
        var assigned = await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(school, vehicle, 1, [teacher]),
            Actor,
            default
        );
        var saved = RecordedRequests.Single(x => x.CommandName == "ReplaceTeacherAssignments").ResponseJson;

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
        var row = RecordedRequests.Single();
        GivenRecorded(
            TestData.WithResponse(
                row,
                $$$"""{"operationId":"{{{row.RequestId}}}","resource":{"vehicleId":"{{{vehicle}}}","schoolId":"{{{school}}}","branchId":"{{{branch}}}","registrationCountryCode":"LT","registrationNumber":"OLD 1","manufacturer":"Old","model":"Stored","manufactureYear":2019,"transmission":"Automatic","status":"Inactive","revision":1,"categories":["B","BE"],"teacherAssignments":[{"teacherId":"{{{teacher}}}","schoolMembershipId":"{{{membership}}}","assignedAt":"2026-11-20T08:30:00+00:00"}]},"replayed":false}"""
            )
        );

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

        var activated = OutboxMessages.Single(x => x.EventType == "VehicleActivated");
        var deactivated = OutboxMessages.Single(x => x.EventType == "VehicleDeactivated");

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

    /// <summary>Creates the vehicle; from then on the repository mock finds the row the service added.</summary>
    private async Task<VehicleMutationDto> CreateAsync()
    {
        var result = await Service.CreateVehicleAsync(TestData.CreateCommand(school, branch), Actor, default);
        var created = AddedVehicles.Last();
        GivenStored(created);
        GivenCreatedHere(created);
        return result;
    }

    private async Task ChangeAsync(Guid vehicle, StateChangeType type, long revision, string key)
    {
        var accepted = await StateChangeService.RequestStateChangeAsync(
            TestData.StateChangeCommand(school, vehicle, type, revision, key) with
            {
                Reason = Reason,
                CorrelationId = "unit-correlation",
            },
            Actor,
            default
        );
        var operation = AddedStateChanges.Single(x => x.OperationId == accepted.OperationId);
        GivenStored(operation);
        // Scheduling already holds the block of this operation; a reactivation of a never active vehicle asks for none.
        GivenBlock(operation.OperationId, vehicle, Guid.NewGuid());
        for (var attempt = 0; attempt < 8; attempt++)
        {
            if (operation.Status is SagaStatus.Completed or SagaStatus.Rejected)
            {
                return;
            }

            Advance(TimeSpan.FromSeconds(310));
            await Processor.ProcessAsync(new(school, operation.OperationId), default);
        }

        Assert.Fail("The state change did not finish.");
    }

    private string Fingerprint(string command)
    {
        return RecordedRequests.Single(x => x.CommandName == command).Fingerprint;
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
