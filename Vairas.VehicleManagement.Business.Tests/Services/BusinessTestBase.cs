namespace Vairas.VehicleManagement.Business.Tests.Services;

/// <summary>
/// Builds the business services with their real authorization rules, command journal and block verifier over mocked
/// repositories, unit of work and outgoing clients. Nothing here opens a connection.
/// </summary>
public abstract class BusinessTestBase
{
    protected static readonly DateTimeOffset Start = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    protected FakeTimeProvider Clock = null!;

    /// <summary>What the clock of the database answers. It is not the clock of the service, as in production.</summary>
    protected DateTimeOffset DatabaseNow;

    protected Guid School;
    protected Guid Branch;
    protected Guid Admin;
    protected Guid Teacher;

    protected Mock<IUnitOfWork> UnitOfWork = null!;
    protected Mock<IUnitOfWorkTransaction> Transaction = null!;
    protected Mock<IVehicleRepository> Vehicles = null!;
    protected Mock<IStateChangeOperationRepository> StateChanges = null!;
    protected Mock<ICommandRequestRepository> CommandRequests = null!;
    protected Mock<IVehicleOperationRepository> Operations = null!;
    protected Mock<IOutboxRepository> Outbox = null!;
    protected Mock<ISchedulingBlockClient> Scheduling = null!;
    protected Mock<ISchoolAuthorityClient> Schools = null!;
    protected Mock<IUserProfileClient> Users = null!;
    protected Mock<ICategoryCatalogue> Catalogue = null!;
    protected Mock<IEventPublisher> Publisher = null!;

    protected VehicleAuthorizationService Authorization = null!;
    protected VehicleCommandJournal Journal = null!;
    protected VehicleBlockVerifier Blocks = null!;
    protected VehicleService Service = null!;
    protected VehicleStateChangeService StateChangeService = null!;
    protected VehicleEligibilityService Eligibility = null!;
    protected StateChangeProcessor Processor = null!;
    protected OutboxDispatcher Dispatcher = null!;

    // The rows the vehicle repository lists. The service adds to them and removes from them through the mock.
    protected List<VehicleCategory> Categories = null!;
    protected List<TeacherAssignment> Assignments = null!;

    /// <summary>The current school membership of a teacher; a teacher without an entry has one equal to the teacher ID.</summary>
    protected Dictionary<Guid, Guid> Memberships = null!;

    // What the services handed to the repositories and asked the other services, in call order.
    protected List<(Guid SchoolId, bool Write)> Transactions = null!;
    protected List<Vehicle> AddedVehicles = null!;
    protected List<VehicleCategory> AddedCategories = null!;
    protected List<VehicleCategory> RemovedCategories = null!;
    protected List<TeacherAssignment> AddedAssignments = null!;
    protected List<TeacherAssignment> RemovedAssignments = null!;
    protected List<StateChangeOperation> AddedStateChanges = null!;
    protected List<VehicleOperation> RecordedOperations = null!;
    protected List<CommandRequest> RecordedRequests = null!;
    protected List<OutboxMessage> OutboxMessages = null!;
    protected List<VehicleAuthorityRequest> AuthorityRequests = null!;

    /// <summary>The administrator with a session that is valid for one more minute.</summary>
    protected VehicleActor Actor => new(Admin, Clock.GetUtcNow().AddMinutes(1));

    [SetUp]
    public void CreateServices()
    {
        Clock = new FakeTimeProvider(Start);
        DatabaseNow = Start;
        (School, Branch, Admin, Teacher) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        (Categories, Assignments, Memberships) = ([], [], []);
        (Transactions, AddedVehicles, AddedCategories, RemovedCategories) = ([], [], [], []);
        (AddedAssignments, RemovedAssignments, AddedStateChanges) = ([], [], []);
        (RecordedOperations, RecordedRequests, OutboxMessages, AuthorityRequests) = ([], [], [], []);

        Transaction = new();
        UnitOfWork = new();
        UnitOfWork
            .Setup(x => x.BeginTransactionAsync(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback((Guid schoolId, bool write, CancellationToken _) => Transactions.Add((schoolId, write)))
            .ReturnsAsync(Transaction.Object);
        UnitOfWork.Setup(x => x.GetDatabaseTimeAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => DatabaseNow);

        Vehicles = new();
        Vehicles.Setup(x => x.Add(Capture.In(AddedVehicles)));
        SetupCategoryRows();
        SetupAssignmentRows();

        StateChanges = new();
        StateChanges.Setup(x => x.Add(Capture.In(AddedStateChanges)));

        CommandRequests = new();
        CommandRequests.Setup(x => x.Add(Capture.In(RecordedRequests)));

        Operations = new();
        Operations.Setup(x => x.Add(Capture.In(RecordedOperations)));

        Outbox = new();
        Outbox.Setup(x => x.Add(Capture.In(OutboxMessages)));

        Scheduling = new();
        Scheduling.SetupGet(x => x.Enabled).Returns(true);

        Schools = new();
        GivenSchoolReplies((_, reply) => reply);

        Users = new();
        GivenTeacherProfile(profile => profile);

        Catalogue = new();
        Catalogue.SetupGet(x => x.Version).Returns("synthetic-unit-v1");
        Catalogue.Setup(x => x.Contains(It.IsAny<string>())).Returns((string code) => code is "B" or "BE");

        Publisher = new();

        Authorization = new(Schools.Object, Users.Object, Clock);
        Journal = new(CommandRequests.Object, Operations.Object);
        Blocks = new(StateChanges.Object, Operations.Object, Scheduling.Object);
        var editGuard = new VehicleEditGuard(
            UnitOfWork.Object,
            Vehicles.Object,
            StateChanges.Object,
            Blocks,
            Authorization,
            Clock
        );
        Service = new(UnitOfWork.Object, Vehicles.Object, Journal, editGuard, Authorization, Catalogue.Object, Clock);
        StateChangeService = new(
            UnitOfWork.Object,
            Vehicles.Object,
            StateChanges.Object,
            CommandRequests.Object,
            Blocks,
            Authorization,
            Scheduling.Object
        );
        Eligibility = new(
            UnitOfWork.Object,
            Vehicles.Object,
            StateChanges.Object,
            Authorization,
            Scheduling.Object,
            Catalogue.Object,
            Clock
        );
        Processor = new(
            UnitOfWork.Object,
            StateChanges.Object,
            Vehicles.Object,
            Operations.Object,
            Outbox.Object,
            Scheduling.Object,
            Blocks,
            Authorization,
            Catalogue.Object
        );
        Dispatcher = new(UnitOfWork.Object, Outbox.Object, Publisher.Object);
    }

    /// <summary>A vehicle of the school that this service created, with the category B.</summary>
    protected Vehicle GivenVehicle(VehicleStatus status = VehicleStatus.Inactive, long revision = 1)
    {
        var vehicle = TestData.Vehicle(School, Branch, status, revision);
        GivenStored(vehicle);
        GivenCategories(vehicle, "B");
        GivenCreatedHere(vehicle);
        return vehicle;
    }

    /// <summary>The repository finds the vehicle by its ID and by the registration it has right now.</summary>
    protected void GivenStored(Vehicle vehicle)
    {
        Vehicles
            .Setup(x => x.FindAsync(vehicle.SchoolId, vehicle.VehicleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(vehicle);
        Vehicles
            .Setup(x =>
                x.FindByRegistrationAsync(
                    vehicle.SchoolId,
                    vehicle.RegistrationCountryCode,
                    vehicle.RegistrationNumber,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(vehicle);
    }

    protected void GivenCategories(Vehicle vehicle, params string[] codes)
    {
        Categories.AddRange(codes.Select(code => TestData.Category(vehicle, code)));
    }

    /// <summary>The teacher is assigned under the given membership, or under the current one when none is given.</summary>
    protected TeacherAssignment GivenAssignment(Vehicle vehicle, Guid teacherId, Guid? schoolMembershipId = null)
    {
        var assignment = TestData.Assignment(
            vehicle,
            teacherId,
            schoolMembershipId ?? Memberships.GetValueOrDefault(teacherId, teacherId),
            Start.AddDays(-1)
        );
        Assignments.Add(assignment);
        return assignment;
    }

    /// <summary>The journal shows that this service created the vehicle, so it was never bookable before.</summary>
    protected void GivenCreatedHere(Vehicle vehicle)
    {
        Operations
            .Setup(x => x.HasCreationRecordAsync(vehicle.SchoolId, vehicle.VehicleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    protected void GivenStateChangeInProgress(Vehicle vehicle)
    {
        StateChanges
            .Setup(x => x.HasUnfinishedAsync(vehicle.SchoolId, vehicle.VehicleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    protected void GivenLastCompleted(Vehicle vehicle, StateChangeOperation operation)
    {
        StateChanges
            .Setup(x => x.FindLastCompletedAsync(vehicle.SchoolId, vehicle.VehicleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(operation);
    }

    /// <summary>The vehicle was deactivated last, and that deactivation left a block in Scheduling.</summary>
    protected StateChangeOperation GivenDeactivatedBefore(Vehicle vehicle)
    {
        var operationId = Guid.NewGuid();
        var deactivation = TestData.StateChange(
            vehicle,
            StateChangeType.Deactivate,
            SagaStatus.Completed,
            Admin,
            Start.AddDays(-1),
            operationId,
            blockId: Guid.NewGuid(),
            blockOperationId: operationId
        );
        GivenLastCompleted(vehicle, deactivation);
        return deactivation;
    }

    protected void GivenStored(StateChangeOperation operation)
    {
        StateChanges
            .Setup(x => x.FindAsync(operation.SchoolId, operation.OperationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(operation);
        StateChanges
            .Setup(x =>
                x.FindForVehicleAsync(
                    operation.SchoolId,
                    operation.VehicleId,
                    operation.OperationId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(operation);
    }

    protected void GivenStored(OutboxMessage message)
    {
        Outbox
            .Setup(x => x.FindAsync(message.SchoolId, message.MessageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(message);
    }

    /// <summary>The idempotency record already exists, as it does when a command is sent again.</summary>
    protected void GivenRecorded(CommandRequest request)
    {
        CommandRequests
            .Setup(x =>
                x.FindAsync(
                    request.SchoolId,
                    request.ActorUserId,
                    request.CommandName,
                    request.IdempotencyKey,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(request);
    }

    /// <summary>Scheduling stored this outcome for the block command of the operation, inside the school.</summary>
    protected BlockResult GivenBlock(
        Guid operationId,
        Guid vehicleId,
        Guid? blockId,
        string status = BlockStatuses.Active
    )
    {
        var block = new BlockResult(operationId, vehicleId, status, blockId, null);
        Scheduling
            .Setup(x => x.FindOutcomeAsync(School, operationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(block);
        return block;
    }

    /// <summary>
    /// School Management confirms exactly what it was asked, for thirty seconds; <paramref name="change"/> alters the
    /// answer. An assignment under a membership that is not the current one is refused.
    /// </summary>
    protected void GivenSchoolReplies(
        Func<VehicleAuthorityRequest, VehicleAuthorityResult, VehicleAuthorityResult> change
    )
    {
        Schools
            .Setup(x => x.ValidateAsync(Capture.In(AuthorityRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (VehicleAuthorityRequest request, CancellationToken _) => change(request, Confirmation(request))
            );
    }

    /// <summary>User Management knows every teacher profile as active; <paramref name="change"/> alters the answer.</summary>
    protected void GivenTeacherProfile(Func<ProfileBinding, ProfileBinding> change)
    {
        Users
            .Setup(x => x.GetTeacherBindingAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid teacherId, CancellationToken _) =>
                    change(new ProfileBinding(ProfileKinds.Teacher, teacherId, teacherId, true))
            );
    }

    protected void GivenInactiveUser(Guid userId)
    {
        Users
            .Setup(x => x.RequireActiveAsync(userId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ForbiddenException());
    }

    /// <summary>Moves the clock of the service and the clock of the database together.</summary>
    protected void Advance(TimeSpan by)
    {
        Clock.Advance(by);
        DatabaseNow += by;
    }

    /// <summary>Something else happens right after the commit with the given number, counted from one.</summary>
    protected void AfterCommit(int number, Action change)
    {
        var commits = 0;
        Transaction
            .Setup(x => x.CommitAsync(It.IsAny<CancellationToken>()))
            .Callback(() =>
            {
                if (++commits == number)
                {
                    change();
                }
            })
            .Returns(Task.CompletedTask);
    }

    protected void VerifyCommitted(Times times)
    {
        Transaction.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), times);
    }

    /// <summary>The command was refused before anyone was asked: no remote call and no transaction.</summary>
    protected void VerifyNobodyWasAsked()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AuthorityRequests, Is.Empty);
            Assert.That(Transactions, Is.Empty);
        });
        Users.Verify(x => x.RequireActiveAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Nothing was written: no row was handed to a repository and nothing was committed.</summary>
    protected void VerifyNothingWritten()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AddedVehicles, Is.Empty);
            Assert.That(AddedCategories, Is.Empty);
            Assert.That(RemovedCategories, Is.Empty);
            Assert.That(AddedAssignments, Is.Empty);
            Assert.That(RemovedAssignments, Is.Empty);
            Assert.That(AddedStateChanges, Is.Empty);
            Assert.That(RecordedOperations, Is.Empty);
            Assert.That(RecordedRequests, Is.Empty);
            Assert.That(OutboxMessages, Is.Empty);
        });
        VerifyCommitted(Times.Never());
    }

    private VehicleAuthorityResult Confirmation(VehicleAuthorityRequest request)
    {
        Guid? membership = request.TeacherId is Guid teacherId
            ? Memberships.GetValueOrDefault(teacherId, teacherId)
            : null;
        return new(
            Allowed: !request.SchoolMembershipId.HasValue || request.SchoolMembershipId == membership,
            SchoolId: request.SchoolId,
            BranchId: request.BranchId,
            ActorUserId: request.ActorUserId,
            TeacherId: request.TeacherId,
            SchoolMembershipId: membership,
            TeacherUserId: request.TeacherId,
            SchoolRevision: 1,
            BranchRevision: request.BranchId.HasValue ? 1 : null,
            MembershipRevision: membership.HasValue ? 1 : null,
            ValidUntil: Clock.GetUtcNow().AddSeconds(30)
        );
    }

    private void SetupCategoryRows()
    {
        Vehicles
            .Setup(x => x.AddCategory(It.IsAny<VehicleCategory>()))
            .Callback(
                (VehicleCategory category) =>
                {
                    AddedCategories.Add(category);
                    Categories.Add(category);
                }
            );
        Vehicles
            .Setup(x => x.RemoveCategory(It.IsAny<VehicleCategory>()))
            .Callback(
                (VehicleCategory category) =>
                {
                    RemovedCategories.Add(category);
                    Categories.Remove(category);
                }
            );
        Vehicles
            .Setup(x => x.ListCategoriesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid vehicleId, CancellationToken _) =>
                    Categories.Where(x => x.SchoolId == schoolId && x.VehicleId == vehicleId).ToArray()
            );
        Vehicles
            .Setup(x =>
                x.HasCategoryAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (Guid schoolId, Guid vehicleId, string code, CancellationToken _) =>
                    Categories.Any(x => x.SchoolId == schoolId && x.VehicleId == vehicleId && x.CategoryCode == code)
            );
    }

    private void SetupAssignmentRows()
    {
        Vehicles
            .Setup(x => x.AddTeacherAssignment(It.IsAny<TeacherAssignment>()))
            .Callback(
                (TeacherAssignment assignment) =>
                {
                    AddedAssignments.Add(assignment);
                    Assignments.Add(assignment);
                }
            );
        Vehicles
            .Setup(x => x.RemoveTeacherAssignment(It.IsAny<TeacherAssignment>()))
            .Callback(
                (TeacherAssignment assignment) =>
                {
                    RemovedAssignments.Add(assignment);
                    Assignments.Remove(assignment);
                }
            );
        Vehicles
            .Setup(x =>
                x.ListTeacherAssignmentsAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                (Guid schoolId, Guid vehicleId, CancellationToken _) =>
                    Assignments.Where(x => x.SchoolId == schoolId && x.VehicleId == vehicleId).ToArray()
            );
        Vehicles
            .Setup(x =>
                x.FindTeacherAssignmentAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (Guid schoolId, Guid vehicleId, Guid teacherId, CancellationToken _) =>
                    Assignments.SingleOrDefault(x =>
                        x.SchoolId == schoolId && x.VehicleId == vehicleId && x.TeacherId == teacherId
                    )
            );
    }
}
