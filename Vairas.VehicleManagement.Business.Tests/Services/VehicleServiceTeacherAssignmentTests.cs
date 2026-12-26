namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleServiceTeacherAssignmentTests : BusinessTestBase
{
    [Test]
    public void Assignment_rejects_inactive_or_misbound_teacher_without_changes()
    {
        var vehicle = GivenVehicle();
        GivenInactiveUser(Teacher);
        GivenTeacherProfile(profile => profile with { Active = false });
        Assert.ThrowsAsync<ForbiddenException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
                Actor,
                default
            )
        );

        Users.Reset();
        GivenTeacherProfile(profile => profile with { UserId = Guid.NewGuid() });
        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher], "teacher-key-02"),
                Actor,
                default
            )
        );

        Assert.That(vehicle.Revision, Is.EqualTo(1));
        VerifyNothingWritten();
    }

    [Test]
    public async Task Assignment_binds_each_teacher_to_the_current_school_membership()
    {
        var vehicle = GivenVehicle();
        var (other, membership, otherMembership) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        Memberships[Teacher] = membership;
        Memberships[other] = otherMembership;
        Advance(TimeSpan.FromSeconds(5));

        var result = await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher, other]),
            Actor,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(
                AddedAssignments.Select(x => (x.TeacherId, x.SchoolMembershipId)),
                Is.EquivalentTo(new[] { (Teacher, membership), (other, otherMembership) })
            );
            Assert.That(AddedAssignments.Select(x => x.AssignedAt), Is.All.EqualTo(DatabaseNow));
            Assert.That(AddedAssignments.Select(x => x.VehicleId), Is.All.EqualTo(vehicle.VehicleId));
            Assert.That(AddedAssignments.Select(x => x.SchoolId), Is.All.EqualTo(School));
            Assert.That(RemovedAssignments, Is.Empty);
            Assert.That(result.Resource.TeacherAssignments, Has.Length.EqualTo(2));
            Assert.That(result.Resource.Revision, Is.EqualTo(2));
            Assert.That(vehicle.UpdatedAt, Is.EqualTo(DatabaseNow));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Assignment_asks_School_Management_about_each_teacher_in_the_branch_of_the_vehicle()
    {
        var vehicle = GivenVehicle();

        await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
            Actor,
            default
        );

        Assert.That(
            AuthorityRequests,
            Is.EqualTo(
                new[]
                {
                    new VehicleAuthorityRequest(School, null, Admin),
                    new VehicleAuthorityRequest(School, Branch, Admin, Teacher),
                }
            )
        );
    }

    [Test]
    public async Task Assignment_under_the_same_membership_is_left_untouched()
    {
        var vehicle = GivenVehicle();
        var assignment = GivenAssignment(vehicle, Teacher);
        var assignedAt = assignment.AssignedAt;

        var result = await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
            Actor,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(AddedAssignments, Is.Empty);
            Assert.That(RemovedAssignments, Is.Empty);
            Assert.That(assignment.AssignedAt, Is.EqualTo(assignedAt));
            Assert.That(result.Resource.TeacherAssignments.Single().AssignedAt, Is.EqualTo(assignedAt));
            Assert.That(result.Resource.Revision, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Assignment_of_a_teacher_who_rejoined_moves_to_the_new_membership()
    {
        var vehicle = GivenVehicle();
        var assignment = GivenAssignment(vehicle, Teacher);
        var next = Guid.NewGuid();
        Memberships[Teacher] = next;

        var result = await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
            Actor,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(assignment.SchoolMembershipId, Is.EqualTo(next));
            Assert.That(assignment.AssignedAt, Is.EqualTo(DatabaseNow));
            Assert.That(AddedAssignments, Is.Empty);
            Assert.That(RemovedAssignments, Is.Empty);
            Assert.That(result.Resource.TeacherAssignments.Single().SchoolMembershipId, Is.EqualTo(next));
        });
    }

    [Test]
    public async Task Assignment_replacement_removes_only_the_teachers_left_out()
    {
        var vehicle = GivenVehicle();
        var other = Guid.NewGuid();
        GivenAssignment(vehicle, Teacher);
        var leftOut = GivenAssignment(vehicle, other);

        var result = await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
            Actor,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(RemovedAssignments, Is.EqualTo(new[] { leftOut }));
            Assert.That(AddedAssignments, Is.Empty);
            Assert.That(result.Resource.TeacherAssignments.Single().TeacherId, Is.EqualTo(Teacher));
        });
    }

    [Test]
    public async Task Empty_teacher_list_removes_every_assignment_without_asking_about_teachers()
    {
        var vehicle = GivenVehicle();
        GivenAssignment(vehicle, Teacher);

        var result = await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(School, vehicle.VehicleId, 1, []),
            Actor,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(result.Resource.TeacherAssignments, Is.Empty);
            Assert.That(RemovedAssignments, Has.Count.EqualTo(1));
            Assert.That(AuthorityRequests, Has.Count.EqualTo(1));
        });
        Users.Verify(x => x.GetTeacherBindingAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Assignment_is_recorded_with_the_expected_revision()
    {
        var vehicle = GivenVehicle();

        var result = await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
            Actor,
            default
        );

        var entry = RecordedOperations.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entry.OperationId, Is.EqualTo(result.OperationId));
            Assert.That(entry.CommandName, Is.EqualTo(CommandNames.ReplaceTeacherAssignments));
            Assert.That(entry.ExpectedVehicleRevision, Is.EqualTo(1));
            Assert.That(entry.ResultingVehicleRevision, Is.EqualTo(2));
            Assert.That(RecordedRequests.Single().CommandName, Is.EqualTo(CommandNames.ReplaceTeacherAssignments));
        });
    }

    [TestCase("key")]
    [TestCase("vehicle")]
    [TestCase("revision")]
    [TestCase("no list")]
    [TestCase("duplicate teacher")]
    [TestCase("empty teacher")]
    [TestCase("too many teachers")]
    public void Assignment_rejects_an_invalid_argument_before_anyone_is_asked(string invalid)
    {
        var command = TestData.TeachersCommand(School, GivenVehicle().VehicleId, 1, [Teacher]);
        command = invalid switch
        {
            "key" => command with { IdempotencyKey = "short" },
            "vehicle" => command with { VehicleId = Guid.Empty },
            "revision" => command with { ExpectedRevision = -1 },
            "no list" => command with { TeacherIds = null! },
            "duplicate teacher" => command with { TeacherIds = [Teacher, Teacher] },
            "empty teacher" => command with { TeacherIds = [Teacher, Guid.Empty] },
            "too many teachers" => command with
            {
                TeacherIds = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray(),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(invalid)),
        };

        Assert.ThrowsAsync<BadRequestException>(() => Service.ReplaceTeacherAssignmentsAsync(command, Actor, default));

        VerifyNobodyWasAsked();
    }

    [Test]
    public void Assignment_to_an_active_vehicle_is_refused_before_any_teacher_is_checked()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
                Actor,
                default
            )
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.VehicleMustBeInactive));
        Users.Verify(x => x.GetTeacherBindingAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyNothingWritten();
    }

    [Test]
    public void Assignment_to_a_deactivated_vehicle_needs_its_active_block()
    {
        var vehicle = GivenVehicle();
        var deactivation = GivenDeactivatedBefore(vehicle);
        GivenBlock(deactivation.OperationId, vehicle.VehicleId, deactivation.BlockId, BlockStatuses.Released);

        var unverified = Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
                Actor,
                default
            )
        );

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.BlockNotVerified));
        VerifyNothingWritten();
    }

    [TestCase("other kind")]
    [TestCase("other profile")]
    [TestCase("no user")]
    public void Assignment_is_denied_when_the_profile_is_not_a_teacher_profile_of_a_user(string wrong)
    {
        var vehicle = GivenVehicle();
        GivenTeacherProfile(profile =>
            wrong switch
            {
                "other kind" => profile with { Kind = "Student" },
                "other profile" => profile with { ProfileId = Guid.NewGuid() },
                _ => profile with { UserId = Guid.Empty },
            }
        );

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
                Actor,
                default
            )
        );

        // Only the administrator was confirmed; School Management was never asked about the teacher.
        Assert.That(AuthorityRequests, Has.Count.EqualTo(1));
        VerifyNothingWritten();
    }

    [Test]
    public void Assignment_is_denied_when_School_Management_does_not_confirm_the_teacher()
    {
        var vehicle = GivenVehicle();
        GivenSchoolReplies((request, reply) => request.TeacherId.HasValue ? reply with { Allowed = false } : reply);

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
                Actor,
                default
            )
        );

        Assert.That(vehicle.Revision, Is.EqualTo(1));
        VerifyNothingWritten();
    }

    [Test]
    public void Assignment_is_trusted_no_longer_than_the_confirmation_of_the_teacher()
    {
        var vehicle = GivenVehicle();
        // The teacher is confirmed for five seconds only; the administrator for thirty.
        GivenSchoolReplies(
            (request, reply) => request.TeacherId.HasValue ? reply with { ValidUntil = Start.AddSeconds(5) } : reply
        );
        DatabaseNow = Start.AddSeconds(10);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
                Actor,
                default
            )
        );

        Assert.Multiple(() =>
        {
            Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
            Assert.That(RecordedOperations, Is.Empty);
            Assert.That(RecordedRequests, Is.Empty);
        });
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task Assignment_without_teachers_is_trusted_as_long_as_the_administrator_is()
    {
        var vehicle = GivenVehicle();
        DatabaseNow = Start.AddSeconds(10);

        var result = await Service.ReplaceTeacherAssignmentsAsync(
            TestData.TeachersCommand(School, vehicle.VehicleId, 1, []),
            Actor,
            default
        );

        Assert.That(result.Resource.Revision, Is.EqualTo(2));
    }

    [Test]
    public void Assignment_rejects_a_stale_expected_revision()
    {
        var vehicle = GivenVehicle(revision: 2);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]),
                Actor,
                default
            )
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.RevisionConflict));
        VerifyNothingWritten();
    }

    [Test]
    public void Assignment_is_not_stored_when_the_vehicle_changed_while_the_teacher_was_checked()
    {
        var vehicle = GivenVehicle();
        Users
            .Setup(x => x.RequireActiveAsync(Teacher, It.IsAny<CancellationToken>()))
            .Callback(() => GivenStored(TestData.Vehicle(School, Branch, revision: 2, vehicleId: vehicle.VehicleId)))
            .Returns(Task.CompletedTask);

        var conflict = Assert.ThrowsAsync<ConflictException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, vehicle.VehicleId, 2, [Teacher]),
                Actor,
                default
            )
        );

        Assert.That(conflict!.Message, Is.EqualTo(ErrorMessages.RevisionConflict));
        VerifyNothingWritten();
    }

    [Test]
    public async Task Assignment_replay_is_returned_before_the_vehicle_and_the_teacher_are_checked()
    {
        var vehicle = GivenVehicle();
        var command = TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]);
        await Service.ReplaceTeacherAssignmentsAsync(command, Actor, default);
        GivenRecorded(RecordedRequests.Single());
        GivenStored(TestData.Vehicle(School, Branch, VehicleStatus.Active, 3, vehicle.VehicleId));
        GivenInactiveUser(Teacher);
        Transactions.Clear();

        var replay = await Service.ReplaceTeacherAssignmentsAsync(command, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Replayed, Is.True);
            Assert.That(replay.Resource.TeacherAssignments.Single().TeacherId, Is.EqualTo(Teacher));
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false) }));
            Assert.That(RecordedOperations, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Assignment_replay_that_was_saved_while_the_teacher_was_checked_is_returned_unchanged()
    {
        var vehicle = GivenVehicle();
        var command = TestData.TeachersCommand(School, vehicle.VehicleId, 1, [Teacher]);
        var saved = new VehicleMutationDto(Guid.NewGuid(), vehicle.ToDto([], []), Replayed: false);
        var record = TestData.CommandRequest(
            School,
            Admin,
            CommandNames.ReplaceTeacherAssignments,
            command.IdempotencyKey,
            CommandFingerprint.Compute(command),
            vehicle.VehicleId,
            JsonSerializer.Serialize(saved, StoredJson.Options)
        );
        CommandRequests
            .SetupSequence(x =>
                x.FindAsync(
                    School,
                    Admin,
                    CommandNames.ReplaceTeacherAssignments,
                    command.IdempotencyKey,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((CommandRequest?)null)
            .ReturnsAsync(record);

        var replay = await Service.ReplaceTeacherAssignmentsAsync(command, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Replayed, Is.True);
            Assert.That(replay.OperationId, Is.EqualTo(saved.OperationId));
            Assert.That(vehicle.Revision, Is.EqualTo(1));
        });
        VerifyNothingWritten();
    }
}
