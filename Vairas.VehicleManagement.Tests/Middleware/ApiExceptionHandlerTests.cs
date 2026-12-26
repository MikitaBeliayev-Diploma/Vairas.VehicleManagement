namespace Vairas.VehicleManagement.Tests.Middleware;

[TestFixture, Category("Unit")]
public sealed class ApiExceptionHandlerTests
{
    private static async Task<(int Status, string Body)> Handle(
        Exception exception,
        CancellationToken aborted = default
    )
    {
        var http = new DefaultHttpContext { RequestAborted = aborted };
        http.Response.Body = new MemoryStream();
        await new ApiExceptionHandler(NullLogger<ApiExceptionHandler>.Instance).TryHandleAsync(
            http,
            exception,
            default
        );
        http.Response.Body.Position = 0;
        return (http.Response.StatusCode, await new StreamReader(http.Response.Body).ReadToEndAsync());
    }

    [TestCaseSource(nameof(Categories))]
    public async Task Each_application_category_maps_to_its_http_status_and_code(
        (VairasBaseException Exception, int Status, string Code) item
    )
    {
        var (status, body) = await Handle(item.Exception);
        using var problem = JsonDocument.Parse(body);
        Assert.That(status, Is.EqualTo(item.Status));
        Assert.That(problem.RootElement.GetProperty("code").GetString(), Is.EqualTo(item.Code));
        Assert.That(problem.RootElement.GetProperty("title").GetString(), Is.EqualTo(item.Exception.Message));
    }

    private static IEnumerable<(VairasBaseException, int, string)> Categories()
    {
        return
        [
            (new BadRequestException(), 400, "VALIDATION_FAILED"),
            (new UnauthorizedException(ErrorMessages.SessionInvalid), 401, "AUTHENTICATION_REQUIRED"),
            (new ForbiddenException(), 403, "ACCESS_DENIED"),
            (new NotFoundException(), 404, "NOT_FOUND"),
            (new ConflictException(ErrorMessages.RevisionConflict), 409, "RESOURCE_CONFLICT"),
            (new UnprocessableEntityException(ErrorMessages.InvalidStateTransition), 422, "BUSINESS_RULE_REJECTED"),
            (new ServiceUnavailableException(ErrorMessages.BlockNotVerified), 503, "DEPENDENCY_UNAVAILABLE"),
        ];
    }

    [Test]
    public async Task Unexpected_failures_are_a_generic_500_without_internal_details()
    {
        var (status, body) = await Handle(new InvalidOperationException("secret-connection-detail"));
        Assert.That(status, Is.EqualTo(500));
        Assert.That(body, Does.Contain("INTERNAL_ERROR"));
        Assert.That(body, Does.Not.Contain("secret-connection-detail"));
    }

    [Test]
    public async Task A_database_failure_is_a_generic_500_without_internal_details()
    {
        var violation = new PostgresException(
            "secret-row-value",
            "ERROR",
            "ERROR",
            PostgresErrorCodes.CheckViolation,
            constraintName: "operation_resolution_time"
        );
        var (status, body) = await Handle(new DbUpdateException("secret-statement", violation));
        Assert.That(status, Is.EqualTo(500));
        Assert.That(body, Does.Contain("INTERNAL_ERROR"));
        Assert.That(
            body,
            Does.Not.Contain("secret-row-value")
                .And.Not.Contain("secret-statement")
                .And.Not.Contain("operation_resolution_time")
                .And.Not.Contain(PostgresErrorCodes.CheckViolation)
        );
    }

    [Test]
    public async Task A_canceled_request_is_not_reported_as_a_server_error()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var (status, body) = await Handle(new OperationCanceledException(), source.Token);
        Assert.That(body, Is.Empty);
        Assert.That(status, Is.Not.EqualTo(500));
    }
}
