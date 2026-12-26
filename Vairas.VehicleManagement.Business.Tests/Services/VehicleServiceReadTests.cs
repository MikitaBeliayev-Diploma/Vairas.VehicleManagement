namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleServiceReadTests : BusinessTestBase
{
    [Test]
    public async Task Get_returns_the_vehicle_with_its_categories_and_teachers_from_a_reading_transaction()
    {
        var vehicle = GivenVehicle(VehicleStatus.Active, revision: 5);
        GivenCategories(vehicle, "BE");
        var assignment = GivenAssignment(vehicle, Teacher);

        var result = await Service.GetVehicleAsync(School, vehicle.VehicleId, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(result.VehicleId, Is.EqualTo(vehicle.VehicleId));
            Assert.That(result.Status, Is.EqualTo(VehicleStatus.Active));
            Assert.That(result.Revision, Is.EqualTo(5));
            Assert.That(result.Categories, Is.EqualTo(new[] { "B", "BE" }));
            Assert.That(
                result.TeacherAssignments,
                Is.EqualTo(
                    new[] { new TeacherAssignmentDto(Teacher, assignment.SchoolMembershipId, assignment.AssignedAt) }
                )
            );
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false) }));
            Assert.That(AuthorityRequests, Is.EqualTo(new[] { new VehicleAuthorityRequest(School, null, Admin) }));
        });
        VerifyCommitted(Times.Never());
    }

    [Test]
    public void Get_rejects_an_empty_identifier_before_anyone_is_asked()
    {
        Assert.ThrowsAsync<BadRequestException>(() => Service.GetVehicleAsync(School, Guid.Empty, Actor, default));

        VerifyNobodyWasAsked();
    }

    [Test]
    public void Get_of_an_unknown_vehicle_is_not_found()
    {
        var missing = Assert.ThrowsAsync<NotFoundException>(() =>
            Service.GetVehicleAsync(School, Guid.NewGuid(), Actor, default)
        );

        Assert.That(missing!.Message, Is.EqualTo(ErrorMessages.NotFound));
    }

    [Test]
    public void Get_of_a_vehicle_of_another_school_is_not_found()
    {
        var foreign = TestData.Vehicle(Guid.NewGuid(), Branch);
        GivenStored(foreign);

        Assert.ThrowsAsync<NotFoundException>(() => Service.GetVehicleAsync(School, foreign.VehicleId, Actor, default));
    }

    [Test]
    public void Get_is_denied_to_an_inactive_administrator_without_reading_anything()
    {
        var vehicle = GivenVehicle();
        GivenInactiveUser(Admin);

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Service.GetVehicleAsync(School, vehicle.VehicleId, Actor, default)
        );

        Assert.That(Transactions, Is.Empty);
    }

    [Test]
    public void Get_returns_nothing_when_the_session_ends_while_reading()
    {
        var vehicle = GivenVehicle();
        DatabaseNow = Start.AddMinutes(2);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() =>
            Service.GetVehicleAsync(School, vehicle.VehicleId, Actor, default)
        );

        Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(101)]
    public void List_rejects_a_page_size_outside_the_limits(int limit)
    {
        Assert.ThrowsAsync<BadRequestException>(() => Service.ListVehiclesAsync(School, null, limit, Actor, default));

        VerifyNobodyWasAsked();
    }

    [Test]
    public void List_rejects_an_empty_cursor()
    {
        Assert.ThrowsAsync<BadRequestException>(() =>
            Service.ListVehiclesAsync(School, Guid.Empty, 10, Actor, default)
        );

        VerifyNobodyWasAsked();
    }

    [Test]
    public async Task List_returns_a_cursor_while_another_vehicle_follows()
    {
        var (first, second) = (GivenVehicle(), GivenVehicle());
        GivenPage(null, 2, first, second);

        var page = await Service.ListVehiclesAsync(School, null, 1, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items.Select(x => x.VehicleId), Is.EqualTo(new[] { first.VehicleId }));
            Assert.That(page.NextCursor, Is.EqualTo(first.VehicleId));
            Assert.That(page.Items.Single().Categories, Is.EqualTo(new[] { "B" }));
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false) }));
        });
    }

    [Test]
    public async Task List_continues_after_the_cursor_and_ends_without_one_on_the_last_page()
    {
        var (first, second) = (GivenVehicle(), GivenVehicle());
        GivenPage(first.VehicleId, 2, second);

        var page = await Service.ListVehiclesAsync(School, first.VehicleId, 1, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items.Select(x => x.VehicleId), Is.EqualTo(new[] { second.VehicleId }));
            Assert.That(page.NextCursor, Is.Null);
        });
    }

    [Test]
    public async Task List_accepts_the_largest_page_and_asks_for_one_vehicle_more()
    {
        GivenPage(null, 101);

        var page = await Service.ListVehiclesAsync(School, null, 100, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items, Is.Empty);
            Assert.That(page.NextCursor, Is.Null);
        });
        Vehicles.Verify(x => x.ListPageAsync(School, null, 101, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public void List_returns_nothing_when_the_session_ends_while_reading()
    {
        GivenPage(null, 11, GivenVehicle());
        DatabaseNow = Start.AddMinutes(2);

        var expired = Assert.ThrowsAsync<UnauthorizedException>(() =>
            Service.ListVehiclesAsync(School, null, 10, Actor, default)
        );

        Assert.That(expired!.Message, Is.EqualTo(ErrorMessages.SessionInvalid));
    }

    private void GivenPage(Guid? after, int take, params Vehicle[] vehicles)
    {
        IReadOnlyList<Vehicle> page = vehicles;
        Vehicles.Setup(x => x.ListPageAsync(School, after, take, It.IsAny<CancellationToken>())).ReturnsAsync(page);
    }
}
