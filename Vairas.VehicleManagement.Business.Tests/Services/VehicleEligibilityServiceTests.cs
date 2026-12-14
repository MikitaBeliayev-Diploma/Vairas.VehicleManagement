namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleEligibilityServiceTests : BusinessTestBase
{
    [Test]
    public async Task Eligibility_reports_status_category_branch_and_teacher_reasons()
    {
        var id = GivenVehicle().VehicleId;

        var result = await Eligibility.GetEligibilityAsync(School, id, Guid.NewGuid(), Teacher, "BE", default);

        Assert.That(
            result.Reasons,
            Is.EquivalentTo(
                new[] { "STATUS_NOT_ACTIVE", "CATEGORY_NOT_SUPPORTED", "TEACHER_NOT_ASSIGNED", "BRANCH_MISMATCH" }
            )
        );
        GivenSchoolReplies((_, reply) => reply with { ValidUntil = Clock.GetUtcNow().AddSeconds(-1) });
        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Eligibility.GetEligibilityAsync(School, id, Branch, Teacher, "B", default)
        );
    }

    [Test]
    public async Task Active_vehicle_with_the_category_the_teacher_and_the_branch_is_eligible()
    {
        var vehicle = GivenEligibleVehicle(revision: 4);

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, " b ", default);

        Assert.Multiple(() =>
        {
            Assert.That(result.Eligible, Is.True);
            Assert.That(result.Reasons, Is.Empty);
            Assert.That(result.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(result.VehicleStatus, Is.EqualTo(VehicleStatus.Active));
            Assert.That(result.VehicleVersion, Is.EqualTo(4));
            // Two short reading transactions around the remote calls; nothing is held open in between.
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false), (School, false) }));
        });
    }

    [Test]
    public async Task Source_is_verified_for_the_branch_of_the_vehicle_and_the_assigned_membership()
    {
        var vehicle = GivenEligibleVehicle();
        var membership = Assignments.Single().SchoolMembershipId;

        // The caller names another branch; the school is asked about the branch the vehicle really belongs to.
        await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Guid.NewGuid(), Teacher, "B", default);

        Assert.That(
            AuthorityRequests,
            Is.EqualTo(new[] { new VehicleAuthorityRequest(School, Branch, null, Teacher, membership) })
        );
    }

    [TestCase(VehicleStatus.Inactive)]
    [TestCase(VehicleStatus.UnderMaintenance)]
    public async Task Vehicle_that_is_not_active_is_not_eligible(VehicleStatus status)
    {
        var vehicle = GivenEligibleVehicle(status);

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default);

        Assert.Multiple(() =>
        {
            Assert.That(result.Eligible, Is.False);
            Assert.That(result.Reasons, Is.EqualTo(new[] { EligibilityReasons.StatusNotActive }));
            Assert.That(result.VehicleStatus, Is.EqualTo(status));
        });
    }

    [Test]
    public async Task Vehicle_with_a_state_change_in_progress_is_not_eligible()
    {
        var vehicle = GivenEligibleVehicle();
        GivenStateChangeInProgress(vehicle);

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default);

        Assert.That(result.Reasons, Is.EqualTo(new[] { EligibilityReasons.StatusNotActive }));
    }

    [Test]
    public async Task State_change_that_starts_while_the_source_is_verified_makes_the_vehicle_not_eligible()
    {
        var vehicle = GivenEligibleVehicle();
        GivenSchoolReplies(
            (_, reply) =>
            {
                GivenStateChangeInProgress(vehicle);
                return reply;
            }
        );

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default);

        Assert.That(result.Reasons, Is.EqualTo(new[] { EligibilityReasons.StatusNotActive }));
    }

    [Test]
    public async Task Category_the_vehicle_does_not_support_is_reported()
    {
        var vehicle = GivenEligibleVehicle();

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "be", default);

        Assert.That(result.Reasons, Is.EqualTo(new[] { EligibilityReasons.CategoryNotSupported }));
    }

    [Test]
    public async Task Category_that_left_the_catalogue_is_not_supported_even_if_the_vehicle_still_has_it()
    {
        var vehicle = GivenEligibleVehicle();
        GivenCategories(vehicle, "C");

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "C", default);

        Assert.That(result.Reasons, Is.EqualTo(new[] { EligibilityReasons.CategoryNotSupported }));
        Vehicles.Verify(
            x => x.HasCategoryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), "C", It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Test]
    public async Task Teacher_who_is_not_assigned_is_reported_and_the_source_is_verified_without_a_teacher()
    {
        var vehicle = GivenEligibleVehicle();

        var result = await Eligibility.GetEligibilityAsync(
            School,
            vehicle.VehicleId,
            Branch,
            Guid.NewGuid(),
            "B",
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(result.Reasons, Is.EqualTo(new[] { EligibilityReasons.TeacherNotAssigned }));
            Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, Branch) }));
        });
        Users.Verify(x => x.GetTeacherBindingAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Branch_other_than_the_branch_of_the_vehicle_is_reported()
    {
        var vehicle = GivenEligibleVehicle();

        var result = await Eligibility.GetEligibilityAsync(
            School,
            vehicle.VehicleId,
            Guid.NewGuid(),
            Teacher,
            "B",
            default
        );

        Assert.That(result.Reasons, Is.EqualTo(new[] { EligibilityReasons.BranchMismatch }));
    }

    [Test]
    public async Task Refusal_of_School_Management_makes_the_vehicle_inactive_and_the_teacher_unassigned_for_the_caller()
    {
        var vehicle = GivenEligibleVehicle();
        GivenSchoolReplies((_, reply) => reply with { Allowed = false });

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default);

        Assert.Multiple(() =>
        {
            Assert.That(result.Eligible, Is.False);
            Assert.That(
                result.Reasons,
                Is.EqualTo(new[] { EligibilityReasons.StatusNotActive, EligibilityReasons.TeacherNotAssigned })
            );
        });
        Users.Verify(x => x.GetTeacherBindingAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Teacher_assigned_under_a_membership_that_is_no_longer_current_is_not_eligible()
    {
        var vehicle = GivenEligibleVehicle();
        // The teacher left and joined the school again: the assignment still names the old membership.
        Memberships[Teacher] = Guid.NewGuid();

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default);

        Assert.That(
            result.Reasons,
            Is.EqualTo(new[] { EligibilityReasons.StatusNotActive, EligibilityReasons.TeacherNotAssigned })
        );
    }

    [Test]
    public async Task Inactive_teacher_profile_is_not_eligible()
    {
        var vehicle = GivenEligibleVehicle();
        GivenTeacherProfile(profile => profile with { Active = false });

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default);

        Assert.That(
            result.Reasons,
            Is.EqualTo(new[] { EligibilityReasons.StatusNotActive, EligibilityReasons.TeacherNotAssigned })
        );
        Users.Verify(x => x.RequireActiveAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Inactive_user_behind_the_teacher_profile_is_not_eligible()
    {
        var vehicle = GivenEligibleVehicle();
        GivenInactiveUser(Teacher);

        var result = await Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default);

        Assert.That(
            result.Reasons,
            Is.EqualTo(new[] { EligibilityReasons.StatusNotActive, EligibilityReasons.TeacherNotAssigned })
        );
    }

    [TestCase("other kind")]
    [TestCase("other profile")]
    [TestCase("other user")]
    public void Teacher_profile_that_does_not_match_the_membership_cannot_be_judged(string wrong)
    {
        var vehicle = GivenEligibleVehicle();
        GivenTeacherProfile(profile =>
            wrong switch
            {
                "other kind" => profile with { Kind = "Student" },
                "other profile" => profile with { ProfileId = Guid.NewGuid() },
                _ => profile with { UserId = Guid.NewGuid() },
            }
        );

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default)
        );
    }

    [Test]
    public void Vehicle_that_changed_while_the_source_was_verified_cannot_be_judged()
    {
        var vehicle = GivenEligibleVehicle();
        GivenSchoolReplies(
            (_, reply) =>
            {
                GivenStored(TestData.Vehicle(School, Branch, VehicleStatus.Active, 2, vehicle.VehicleId));
                return reply;
            }
        );

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default)
        );
    }

    [Test]
    public void Confirmation_that_ran_out_by_the_clock_of_the_database_cannot_be_used()
    {
        var vehicle = GivenEligibleVehicle();
        DatabaseNow = Start.AddSeconds(30);

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Eligibility.GetEligibilityAsync(School, vehicle.VehicleId, Branch, Teacher, "B", default)
        );
    }

    [Test]
    public void Unknown_vehicle_is_not_found_and_nobody_is_asked_about_it()
    {
        Assert.ThrowsAsync<NotFoundException>(() =>
            Eligibility.GetEligibilityAsync(School, Guid.NewGuid(), Branch, Teacher, "B", default)
        );

        Assert.That(AuthorityRequests, Is.Empty);
    }

    [TestCase("school")]
    [TestCase("vehicle")]
    [TestCase("branch")]
    [TestCase("teacher")]
    [TestCase("blank category")]
    [TestCase("long category")]
    public void Eligibility_rejects_an_invalid_argument_before_anything_is_read(string invalid)
    {
        var vehicle = GivenEligibleVehicle();
        var (school, id, branch, teacher, category) = (School, vehicle.VehicleId, Branch, Teacher, "B");
        switch (invalid)
        {
            case "school":
                school = Guid.Empty;
                break;
            case "vehicle":
                id = Guid.Empty;
                break;
            case "branch":
                branch = Guid.Empty;
                break;
            case "teacher":
                teacher = Guid.Empty;
                break;
            case "blank category":
                category = " ";
                break;
            default:
                category = new string('C', VehicleCategoryMetadata.CategoryCodeMaxLength + 1);
                break;
        }

        Assert.ThrowsAsync<BadRequestException>(() =>
            Eligibility.GetEligibilityAsync(school, id, branch, teacher, category, default)
        );

        VerifyNobodyWasAsked();
    }

    [Test]
    public async Task Scheduling_snapshot_repeats_the_question_and_is_valid_for_fifteen_seconds()
    {
        var vehicle = GivenEligibleVehicle(revision: 6);

        var snapshot = await Eligibility.GetSchedulingSnapshotAsync(
            School,
            vehicle.VehicleId,
            Branch,
            Teacher,
            "b",
            default
        );

        Assert.That(
            snapshot,
            Is.EqualTo(
                new SchedulingVehicleSnapshotDto(
                    vehicle.VehicleId,
                    School,
                    Teacher,
                    Branch,
                    "B",
                    Revision: 6,
                    Eligible: true,
                    GateSupported: true,
                    Start.AddSeconds(15)
                )
            )
        );
    }

    [Test]
    public async Task Scheduling_snapshot_is_valid_no_longer_than_the_confirmation_of_the_source()
    {
        var vehicle = GivenEligibleVehicle();
        GivenSchoolReplies((_, reply) => reply with { ValidUntil = Start.AddSeconds(5) });

        var snapshot = await Eligibility.GetSchedulingSnapshotAsync(
            School,
            vehicle.VehicleId,
            Branch,
            Teacher,
            "B",
            default
        );

        Assert.That(snapshot.ValidUntil, Is.EqualTo(Start.AddSeconds(5)));
    }

    [Test]
    public async Task Scheduling_snapshot_of_an_ineligible_vehicle_says_so_and_tells_whether_the_gate_works()
    {
        var vehicle = GivenEligibleVehicle(VehicleStatus.Inactive);
        Scheduling.SetupGet(x => x.Enabled).Returns(false);

        var snapshot = await Eligibility.GetSchedulingSnapshotAsync(
            School,
            vehicle.VehicleId,
            Branch,
            Teacher,
            "B",
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.Eligible, Is.False);
            Assert.That(snapshot.GateSupported, Is.False);
        });
    }

    [Test]
    public async Task Ownership_snapshot_confirms_the_school_of_the_vehicle_for_fifteen_seconds()
    {
        var vehicle = GivenVehicle(revision: 7);
        DatabaseNow = Start.AddSeconds(3);

        var snapshot = await Eligibility.GetOwnershipSnapshotAsync(School, vehicle.VehicleId, default);

        Assert.Multiple(() =>
        {
            Assert.That(
                snapshot,
                Is.EqualTo(
                    new VehicleOwnershipSnapshotDto(
                        vehicle.VehicleId,
                        School,
                        Revision: 7,
                        GateSupported: true,
                        Start.AddSeconds(18)
                    )
                )
            );
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false) }));
            Assert.That(AuthorityRequests, Is.Empty);
        });
    }

    [Test]
    public void Ownership_snapshot_of_an_unknown_vehicle_is_not_found()
    {
        Assert.ThrowsAsync<NotFoundException>(() =>
            Eligibility.GetOwnershipSnapshotAsync(School, Guid.NewGuid(), default)
        );
    }

    [Test]
    public void Ownership_snapshot_rejects_empty_identifiers_before_anything_is_read()
    {
        Assert.ThrowsAsync<BadRequestException>(() =>
            Eligibility.GetOwnershipSnapshotAsync(Guid.Empty, Guid.NewGuid(), default)
        );
        Assert.ThrowsAsync<BadRequestException>(() =>
            Eligibility.GetOwnershipSnapshotAsync(School, Guid.Empty, default)
        );

        Assert.That(Transactions, Is.Empty);
    }

    /// <summary>A vehicle of the branch with the category B and the teacher assigned under the current membership.</summary>
    private Vehicle GivenEligibleVehicle(VehicleStatus status = VehicleStatus.Active, long revision = 1)
    {
        var vehicle = GivenVehicle(status, revision);
        GivenAssignment(vehicle, Teacher);
        return vehicle;
    }
}
