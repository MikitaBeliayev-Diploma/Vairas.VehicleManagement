namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleAuthorizationServiceTests : BusinessTestBase
{
    [Test]
    public async Task Administrator_is_trusted_no_longer_than_School_Management_confirmed()
    {
        var actor = await Authorization.AuthorizeAdministratorAsync(School, Branch, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(actor.UserId, Is.EqualTo(Admin));
            // The session lasts a minute, the confirmation thirty seconds.
            Assert.That(actor.ValidUntil, Is.EqualTo(Start.AddSeconds(30)));
            Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, Branch, Admin) }));
        });
        Users.Verify(x => x.RequireActiveAsync(Admin, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Administrator_is_trusted_no_longer_than_the_session_lasts()
    {
        var session = new VehicleActor(Admin, Start.AddSeconds(10));

        var actor = await Authorization.AuthorizeAdministratorAsync(School, null, session, default);

        Assert.That(actor.ValidUntil, Is.EqualTo(Start.AddSeconds(10)));
    }

    [Test]
    public void Administrator_without_a_school_is_rejected_before_anyone_is_asked()
    {
        Assert.ThrowsAsync<BadRequestException>(() =>
            Authorization.AuthorizeAdministratorAsync(Guid.Empty, null, Actor, default)
        );

        VerifyNobodyWasAsked();
    }

    [Test]
    public void Session_that_ended_is_refused_before_anyone_is_asked()
    {
        var ended = new VehicleActor(Admin, Start);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() =>
            Authorization.AuthorizeAdministratorAsync(School, null, ended, default)
        );

        Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
        VerifyNobodyWasAsked();
    }

    [Test]
    public void Inactive_administrator_is_denied_before_School_Management_is_asked()
    {
        GivenInactiveUser(Admin);

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Authorization.AuthorizeAdministratorAsync(School, null, Actor, default)
        );

        Assert.That(AuthorityRequests, Is.Empty);
    }

    [Test]
    public void Administrator_School_Management_does_not_confirm_is_denied()
    {
        GivenSchoolReplies((_, reply) => reply with { Allowed = false });

        var denied = Assert.ThrowsAsync<ForbiddenException>(() =>
            Authorization.AuthorizeAdministratorAsync(School, null, Actor, default)
        );

        Assert.That(denied!.Message, Is.EqualTo(ErrorMessages.AccessDenied));
    }

    [Test]
    public async Task Stored_request_is_confirmed_for_its_administrator_without_a_session()
    {
        var validUntil = await Authorization.ConfirmAdministratorAsync(School, Branch, Admin, default);

        Assert.Multiple(() =>
        {
            Assert.That(validUntil, Is.EqualTo(Start.AddSeconds(30)));
            Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, Branch, Admin) }));
        });
        Users.Verify(x => x.RequireActiveAsync(Admin, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public void Stored_request_of_an_administrator_who_became_inactive_is_denied()
    {
        GivenInactiveUser(Admin);

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Authorization.ConfirmAdministratorAsync(School, Branch, Admin, default)
        );
    }

    [Test]
    public async Task Teacher_is_confirmed_under_the_current_membership()
    {
        var membership = Guid.NewGuid();
        Memberships[Teacher] = membership;

        var teacher = await Authorization.AuthorizeTeacherAsync(School, Branch, Admin, Teacher, default);

        Assert.Multiple(() =>
        {
            Assert.That(teacher, Is.EqualTo(new TeacherAuthority(membership, Start.AddSeconds(30))));
            Assert.That(
                AuthorityRequests,
                Is.EqualTo(new[] { new VehicleAuthorityRequest(School, Branch, Admin, Teacher) })
            );
        });
        Users.Verify(x => x.RequireActiveAsync(Teacher, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase("other kind")]
    [TestCase("other profile")]
    [TestCase("no user")]
    [TestCase("inactive")]
    public void Profile_that_is_not_an_active_teacher_profile_of_a_user_is_denied(string wrong)
    {
        GivenTeacherProfile(profile =>
            wrong switch
            {
                "other kind" => profile with { Kind = "Administrator" },
                "other profile" => profile with { ProfileId = Guid.NewGuid() },
                "no user" => profile with { UserId = Guid.Empty },
                _ => profile with { Active = false },
            }
        );

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Authorization.AuthorizeTeacherAsync(School, Branch, Admin, Teacher, default)
        );

        Assert.That(AuthorityRequests, Is.Empty);
        Users.Verify(x => x.RequireActiveAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public void Teacher_whose_user_is_inactive_is_denied_before_School_Management_is_asked()
    {
        GivenInactiveUser(Teacher);

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Authorization.AuthorizeTeacherAsync(School, Branch, Admin, Teacher, default)
        );

        Assert.That(AuthorityRequests, Is.Empty);
    }

    [Test]
    public void Teacher_School_Management_does_not_confirm_is_denied()
    {
        GivenSchoolReplies((_, reply) => reply with { Allowed = false });

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Authorization.AuthorizeTeacherAsync(School, Branch, Admin, Teacher, default)
        );
    }

    [Test]
    public void Membership_of_another_person_than_the_teacher_profile_is_not_trusted()
    {
        GivenSchoolReplies((_, reply) => reply with { TeacherUserId = Guid.NewGuid() });

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Authorization.AuthorizeTeacherAsync(School, Branch, Admin, Teacher, default)
        );
    }

    [TestCase("no membership")]
    [TestCase("empty membership")]
    [TestCase("no teacher user")]
    [TestCase("empty teacher user")]
    [TestCase("no membership revision")]
    [TestCase("zero membership revision")]
    public void Confirmation_of_a_teacher_without_a_complete_membership_is_not_trusted(string missing)
    {
        GivenSchoolReplies(
            (_, reply) =>
                missing switch
                {
                    "no membership" => reply with { SchoolMembershipId = null },
                    "empty membership" => reply with { SchoolMembershipId = Guid.Empty },
                    "no teacher user" => reply with { TeacherUserId = null },
                    "empty teacher user" => reply with { TeacherUserId = Guid.Empty },
                    "no membership revision" => reply with { MembershipRevision = null },
                    _ => reply with { MembershipRevision = 0 },
                }
        );

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Authorization.AuthorizeTeacherAsync(School, Branch, Admin, Teacher, default)
        );
    }

    [Test]
    public async Task Source_of_a_vehicle_without_the_teacher_is_verified_for_the_branch_alone()
    {
        var source = await Authorization.VerifySourceAsync(School, Branch, assignment: null, default);

        Assert.Multiple(() =>
        {
            Assert.That(source, Is.EqualTo(new SourceVerification(true, Start.AddSeconds(30))));
            Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, Branch) }));
        });
        Users.Verify(x => x.GetTeacherBindingAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Source_with_an_assigned_teacher_is_verified_for_the_membership_of_the_assignment()
    {
        var assignment = GivenAssignment(TestData.Vehicle(School, Branch), Teacher);

        var source = await Authorization.VerifySourceAsync(School, Branch, assignment, default);

        Assert.Multiple(() =>
        {
            Assert.That(source, Is.EqualTo(new SourceVerification(true, Start.AddSeconds(30))));
            Assert.That(
                AuthorityRequests,
                Is.EqualTo(
                    new[] { new VehicleAuthorityRequest(School, Branch, null, Teacher, assignment.SchoolMembershipId) }
                )
            );
        });
    }

    [Test]
    public async Task Refusal_of_the_source_is_an_answer_not_an_error()
    {
        GivenSchoolReplies((_, reply) => reply with { Allowed = false });

        var source = await Authorization.VerifySourceAsync(School, Branch, assignment: null, default);

        Assert.That(source, Is.EqualTo(new SourceVerification(false, Start.AddSeconds(30))));
    }

    [Test]
    public void Confirmed_source_under_another_membership_than_the_assignment_is_not_trusted()
    {
        var assignment = GivenAssignment(TestData.Vehicle(School, Branch), Teacher);
        GivenSchoolReplies((_, reply) => reply with { Allowed = true, SchoolMembershipId = Guid.NewGuid() });

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Authorization.VerifySourceAsync(School, Branch, assignment, default)
        );
    }

    [TestCase("other kind")]
    [TestCase("other profile")]
    [TestCase("other user")]
    public void Source_whose_teacher_profile_does_not_match_the_membership_is_not_trusted(string wrong)
    {
        var assignment = GivenAssignment(TestData.Vehicle(School, Branch), Teacher);
        GivenTeacherProfile(profile =>
            wrong switch
            {
                "other kind" => profile with { Kind = "Student" },
                "other profile" => profile with { ProfileId = Guid.NewGuid() },
                _ => profile with { UserId = Guid.NewGuid() },
            }
        );

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Authorization.VerifySourceAsync(School, Branch, assignment, default)
        );
    }

    [Test]
    public async Task Source_with_an_inactive_teacher_profile_is_refused_without_asking_about_the_user()
    {
        var assignment = GivenAssignment(TestData.Vehicle(School, Branch), Teacher);
        GivenTeacherProfile(profile => profile with { Active = false });

        var source = await Authorization.VerifySourceAsync(School, Branch, assignment, default);

        Assert.That(source.Allowed, Is.False);
        Users.Verify(x => x.RequireActiveAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Source_with_an_inactive_user_behind_the_teacher_is_refused()
    {
        var assignment = GivenAssignment(TestData.Vehicle(School, Branch), Teacher);
        GivenInactiveUser(Teacher);

        var source = await Authorization.VerifySourceAsync(School, Branch, assignment, default);

        Assert.That(source, Is.EqualTo(new SourceVerification(false, Start.AddSeconds(30))));
    }

    [TestCase("other school")]
    [TestCase("other branch")]
    [TestCase("other actor")]
    [TestCase("other teacher")]
    [TestCase("expired")]
    [TestCase("no school revision")]
    [TestCase("no branch revision")]
    [TestCase("zero branch revision")]
    public void Answer_that_does_not_repeat_the_request_or_is_out_of_date_is_not_trusted(string wrong)
    {
        var request = new VehicleAuthorityRequest(School, Branch, Admin, Teacher);
        var valid = ValidAnswer(request);
        var answer = wrong switch
        {
            "other school" => valid with { SchoolId = Guid.NewGuid() },
            "other branch" => valid with { BranchId = Guid.NewGuid() },
            "other actor" => valid with { ActorUserId = Guid.NewGuid() },
            "other teacher" => valid with { TeacherId = Guid.NewGuid() },
            "expired" => valid with { ValidUntil = Start },
            "no school revision" => valid with { SchoolRevision = 0 },
            "no branch revision" => valid with { BranchRevision = null },
            _ => valid with { BranchRevision = 0 },
        };

        Assert.DoesNotThrow(() => Authorization.RequireAuthority(request, valid));
        Assert.Throws<ServiceUnavailableException>(() => Authorization.RequireAuthority(request, answer));
    }

    [Test]
    public void Untrusted_answer_is_reported_as_unavailable_even_when_it_refuses()
    {
        var request = new VehicleAuthorityRequest(School, null, Admin);
        var answer = ValidAnswer(request) with { SchoolId = Guid.NewGuid(), Allowed = false };

        Assert.Throws<ServiceUnavailableException>(() => Authorization.RequireAuthority(request, answer));
    }

    [Test]
    public void Answer_for_a_school_alone_needs_no_branch_revision()
    {
        var request = new VehicleAuthorityRequest(School, null, Admin);
        var answer = ValidAnswer(request) with { BranchRevision = null };

        Assert.That(Authorization.RequireAuthority(request, answer), Is.EqualTo(Start.AddSeconds(30)));
    }

    [Test]
    public void Refusal_under_another_membership_is_a_refusal()
    {
        var request = new VehicleAuthorityRequest(School, Branch, null, Teacher, Guid.NewGuid());
        var answer = ValidAnswer(request) with { Allowed = false };

        Assert.Throws<ForbiddenException>(() => Authorization.RequireAuthority(request, answer));
    }

    [Test]
    public void Session_is_valid_until_its_last_moment_exclusive()
    {
        var actor = new VehicleActor(Admin, Start.AddSeconds(1));

        Assert.DoesNotThrow(() => Authorization.RequireValidSession(actor, Start));
        var expired = Assert.Throws<UnauthorizedException>(() =>
            Authorization.RequireValidSession(actor, Start.AddSeconds(1))
        );
        Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
    }

    [Test]
    public void Session_without_a_user_is_not_a_valid_request()
    {
        Assert.Throws<BadRequestException>(() =>
            Authorization.RequireValidSession(new VehicleActor(Guid.Empty, Start.AddMinutes(1)), Start)
        );
    }

    /// <summary>A complete answer that confirms exactly the request, for thirty seconds.</summary>
    private VehicleAuthorityResult ValidAnswer(VehicleAuthorityRequest request)
    {
        return new(
            Allowed: true,
            SchoolId: request.SchoolId,
            BranchId: request.BranchId,
            ActorUserId: request.ActorUserId,
            TeacherId: request.TeacherId,
            SchoolMembershipId: request.TeacherId.HasValue ? Guid.NewGuid() : null,
            TeacherUserId: request.TeacherId,
            SchoolRevision: 1,
            BranchRevision: request.BranchId.HasValue ? 1 : null,
            MembershipRevision: request.TeacherId.HasValue ? 1 : null,
            ValidUntil: Start.AddSeconds(30)
        );
    }
}
