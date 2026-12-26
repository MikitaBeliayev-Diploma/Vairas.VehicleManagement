namespace Vairas.VehicleManagement.Tests.Infrastructure;

/// <summary>
/// Stands in for the four neighbour services at the HTTP level: Authentication, User Management, School Management
/// and Scheduling. It runs in memory and is the transport of the outgoing HTTP client of the service under test, so
/// the real typed clients, the workload token provider and the actor factory run in every API test.
/// Each neighbour answers only on its own host name: a client that calls the wrong service gets 404.
/// Tests change the answers only between requests.
/// </summary>
public sealed class DependencyServer : IAsyncDisposable
{
    public const string AuthenticationUrl = "https://authentication.test";
    public const string UserManagementUrl = "https://user-management.test";
    public const string SchoolManagementUrl = "https://school-management.test";
    public const string SchedulingUrl = "https://scheduling.test";
    public const string ClientId = "vehicle-management";
    public const string ClientSecret = "synthetic-test-credential";

    private const string WorkloadToken = "synthetic-workload-token";
    private const string SigningKeyId = "vehicle-integration-test";

    private readonly RSA rsa = RSA.Create(2048);
    private readonly Lock state = new();

    // Like Scheduling, an outcome is only visible inside the school that owns the command.
    private readonly Dictionary<Guid, Guid> blockSchools = [];
    private WebApplication? app;

    /// <summary>User Management: the identity of a user token and the user profile that belongs to it.</summary>
    public Dictionary<Guid, Guid> Users { get; } = [];

    /// <summary>User Management: deactivated users. A teacher profile has the same identifier as its user.</summary>
    public HashSet<Guid> InactiveUsers { get; } = [];

    /// <summary>School Management: when false, every authority question is answered with "not allowed".</summary>
    public bool SchoolAllows { get; set; } = true;

    /// <summary>
    /// School Management: the school membership of a teacher. A teacher without an entry has a membership with the
    /// same identifier as the teacher.
    /// </summary>
    public Dictionary<Guid, Guid> Memberships { get; } = [];

    /// <summary>Scheduling: every request is answered with 503.</summary>
    public bool SchedulingUnavailable { get; set; }

    /// <summary>Scheduling: a block is refused because the vehicle has future lessons.</summary>
    public bool SchedulingRejectsBlocks { get; set; }

    /// <summary>
    /// Scheduling: the next block is stored, but the caller gets a gateway timeout instead of the answer.
    /// The flag turns itself off after one request.
    /// </summary>
    public bool SchedulingLosesNextBlockAnswer { get; set; }

    /// <summary>Scheduling: the number of block commands received.</summary>
    public int Blocks { get; private set; }

    /// <summary>Scheduling: the number of release commands carried out.</summary>
    public int Releases { get; private set; }

    /// <summary>Scheduling: the stored outcome of every block command, by the operation that asked for it.</summary>
    public Dictionary<Guid, BlockResult> BlockOutcomes { get; } = [];

    public List<string> ReleaseReasons { get; } = [];

    public async Task StartAsync()
    {
        // An empty builder reads no configuration files, so the settings of the service under test in the output
        // folder (allowed hosts, for one) do not apply to this server.
        var builder = WebApplication.CreateEmptyBuilder(new());
        builder.WebHost.UseTestServer();
        builder.Services.AddRoutingCore();
        app = builder.Build();
        app.Use(RequireWorkloadTokenAsync);
        MapAuthentication(app);
        MapUserManagement(app);
        MapSchoolManagement(app);
        MapScheduling(app);
        await app.StartAsync();
    }

    /// <summary>A transport that delivers requests to this server without a network.</summary>
    public HttpMessageHandler CreateHandler()
    {
        return app!.GetTestServer().CreateHandler();
    }

    /// <summary>Puts every answer back to its default and forgets what Scheduling stored.</summary>
    public void Reset()
    {
        lock (state)
        {
            Users.Clear();
            InactiveUsers.Clear();
            SchoolAllows = true;
            Memberships.Clear();
            SchedulingUnavailable = false;
            SchedulingRejectsBlocks = false;
            SchedulingLosesNextBlockAnswer = false;
            Blocks = 0;
            Releases = 0;
            BlockOutcomes.Clear();
            ReleaseReasons.Clear();
            blockSchools.Clear();
        }
    }

    /// <summary>Signs a token as Authentication would. The service under test reads the public key from this server.</summary>
    public string Token(string subject, string audience, string scope)
    {
        var claims = new[]
        {
            new Claim("sub", subject),
            new Claim("sid", Guid.NewGuid().ToString("D")),
            new Claim("scope", scope),
        };
        var token = new JwtSecurityToken(
            AuthenticationUrl,
            audience,
            claims,
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(10),
            new SigningCredentials(new RsaSecurityKey(rsa) { KeyId = SigningKeyId }, SecurityAlgorithms.RsaSha256)
        );
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async ValueTask DisposeAsync()
    {
        if (app is not null)
        {
            await app.DisposeAsync();
        }

        rsa.Dispose();
    }

    private static string Host(string url)
    {
        return new Uri(url).Host;
    }

    /// <summary>Internal routes of every neighbour accept only the workload token this server issued.</summary>
    private static Task RequireWorkloadTokenAsync(HttpContext http, RequestDelegate next)
    {
        if (
            http.Request.Path.StartsWithSegments("/internal")
            && http.Request.Headers.Authorization != "Bearer " + WorkloadToken
        )
        {
            http.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        return next(http);
    }

    private void MapAuthentication(WebApplication app)
    {
        var authentication = app.MapGroup("").RequireHost(Host(AuthenticationUrl));
        authentication.MapGet("/.well-known/openid-configuration", DescribeIssuer);
        authentication.MapGet("/jwks", PublishSigningKey);
        // The cast keeps the answer: without it the method would be taken for a plain request delegate.
        authentication.MapPost("/connect/token", (Delegate)IssueWorkloadTokenAsync);
        authentication.MapPost("/internal/v1/sessions/validate", ValidateSession);
    }

    private void MapUserManagement(WebApplication app)
    {
        var userManagement = app.MapGroup("").RequireHost(Host(UserManagementUrl));
        userManagement.MapGet("/api/v1/users/me", ReadSelfProfile);
        userManagement.MapGet("/internal/v1/users/{userId:guid}/status", ReadUserStatus);
        userManagement.MapGet("/internal/v1/profiles/teacher/{teacherId:guid}", ReadTeacherBinding);
    }

    private void MapSchoolManagement(WebApplication app)
    {
        var schoolManagement = app.MapGroup("").RequireHost(Host(SchoolManagementUrl));
        schoolManagement.MapPost("/internal/v1/vehicle-authority/validate", ValidateVehicleAuthority);
    }

    private void MapScheduling(WebApplication app)
    {
        var scheduling = app.MapGroup("/internal/v1/vehicle-blocks").RequireHost(Host(SchedulingUrl));
        scheduling.MapPost("", BlockVehicle);
        scheduling.MapGet("/by-operation/{operationId:guid}", FindBlockOutcome);
        scheduling.MapPost("/{blockId:guid}/release", ReleaseBlock);
    }

    private static IResult DescribeIssuer()
    {
        return Results.Json(
            new
            {
                issuer = AuthenticationUrl,
                jwks_uri = AuthenticationUrl + "/jwks",
                authorization_endpoint = AuthenticationUrl + "/authorize",
                token_endpoint = AuthenticationUrl + "/connect/token",
            }
        );
    }

    private IResult PublishSigningKey()
    {
        var key = JsonWebKeyConverter.ConvertFromRSASecurityKey(
            new RsaSecurityKey(rsa.ExportParameters(false)) { KeyId = SigningKeyId }
        );
        return Results.Json(
            new
            {
                keys = new[]
                {
                    new
                    {
                        kty = key.Kty,
                        kid = key.Kid,
                        n = key.N,
                        e = key.E,
                        alg = "RS256",
                        use = "sig",
                    },
                },
            }
        );
    }

    private static async Task<IResult> IssueWorkloadTokenAsync(HttpContext http)
    {
        var form = await http.Request.ReadFormAsync();
        if (
            form["grant_type"] != "client_credentials"
            || form["client_id"] != ClientId
            || form["client_secret"] != ClientSecret
        )
        {
            return Results.Unauthorized();
        }

        return Results.Json(
            new
            {
                access_token = WorkloadToken,
                token_type = "Bearer",
                expires_in = 3600,
            }
        );
    }

    private static IResult ValidateSession(JsonElement request)
    {
        return Results.Json(
            new
            {
                active = true,
                identityId = request.GetProperty("identityId").GetGuid(),
                sessionId = request.GetProperty("sessionId").GetGuid(),
                validUntil = DateTimeOffset.UtcNow.AddMinutes(5),
            }
        );
    }

    /// <summary>
    /// The only route that is called with the token of the user. The service under test has already checked its
    /// signature, so this server only reads who the user is.
    /// </summary>
    private IResult ReadSelfProfile(HttpContext http)
    {
        var authorization = http.Request.Headers.Authorization.ToString();
        var tokens = new JwtSecurityTokenHandler();
        if (!authorization.StartsWith("Bearer ", StringComparison.Ordinal) || !tokens.CanReadToken(authorization[7..]))
        {
            return Results.Unauthorized();
        }

        lock (state)
        {
            if (
                !Guid.TryParse(tokens.ReadJwtToken(authorization[7..]).Subject, out var identityId)
                || !Users.TryGetValue(identityId, out var userId)
            )
            {
                return Results.NotFound();
            }

            return Results.Json(new { userId, status = InactiveUsers.Contains(userId) ? "Inactive" : "Active" });
        }
    }

    private IResult ReadUserStatus(Guid userId)
    {
        lock (state)
        {
            return Results.Json(new { userId, active = !InactiveUsers.Contains(userId) });
        }
    }

    private IResult ReadTeacherBinding(Guid teacherId)
    {
        lock (state)
        {
            return Results.Json(
                new
                {
                    kind = "Teacher",
                    profileId = teacherId,
                    userId = teacherId,
                    active = !InactiveUsers.Contains(teacherId),
                }
            );
        }
    }

    /// <summary>
    /// Repeats the question in the answer, as School Management does. A question about a membership is allowed
    /// only for the membership the teacher has now.
    /// </summary>
    private IResult ValidateVehicleAuthority(JsonElement request)
    {
        var branchId = OptionalGuid(request, "branchId");
        var teacherId = OptionalGuid(request, "teacherId");
        var askedMembershipId = OptionalGuid(request, "schoolMembershipId");
        lock (state)
        {
            Guid? membershipId = teacherId is Guid teacher ? Memberships.GetValueOrDefault(teacher, teacher) : null;
            return Results.Json(
                new
                {
                    allowed = SchoolAllows && (!askedMembershipId.HasValue || askedMembershipId == membershipId),
                    schoolId = request.GetProperty("schoolId").GetGuid(),
                    branchId,
                    actorUserId = OptionalGuid(request, "actorUserId"),
                    teacherId,
                    schoolMembershipId = membershipId,
                    teacherUserId = teacherId,
                    schoolRevision = 1,
                    branchRevision = branchId.HasValue ? 1 : (int?)null,
                    membershipRevision = membershipId.HasValue ? 1 : (int?)null,
                    validUntil = DateTimeOffset.UtcNow.AddSeconds(30),
                }
            );
        }
    }

    private IResult BlockVehicle(JsonElement request)
    {
        lock (state)
        {
            if (SchedulingUnavailable)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            Blocks++;
            var operationId = request.GetProperty("operationId").GetGuid();
            var outcome = new BlockResult(
                operationId,
                request.GetProperty("vehicleId").GetGuid(),
                SchedulingRejectsBlocks ? "Rejected" : "Active",
                SchedulingRejectsBlocks ? null : Guid.NewGuid(),
                SchedulingRejectsBlocks ? "FUTURE_LESSONS_EXIST" : null
            );
            BlockOutcomes[operationId] = outcome;
            blockSchools[operationId] = request.GetProperty("schoolId").GetGuid();
            if (SchedulingLosesNextBlockAnswer)
            {
                SchedulingLosesNextBlockAnswer = false;
                return Results.StatusCode(StatusCodes.Status504GatewayTimeout);
            }

            return BlockAnswer(outcome);
        }
    }

    private IResult FindBlockOutcome(Guid operationId, Guid schoolId)
    {
        lock (state)
        {
            if (SchedulingUnavailable)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            return
                blockSchools.GetValueOrDefault(operationId) == schoolId
                && BlockOutcomes.TryGetValue(operationId, out var outcome)
                ? BlockAnswer(outcome)
                : Results.NotFound();
        }
    }

    private IResult ReleaseBlock(Guid blockId, JsonElement request)
    {
        lock (state)
        {
            if (SchedulingUnavailable)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            var owningOperationId = request.GetProperty("operationId").GetGuid();
            if (blockSchools.GetValueOrDefault(owningOperationId) != request.GetProperty("schoolId").GetGuid())
            {
                return Results.NotFound();
            }

            Releases++;
            ReleaseReasons.Add(request.GetProperty("reason").GetString()!);
            var released = BlockOutcomes[owningOperationId] with { Status = "Released" };
            BlockOutcomes[owningOperationId] = released;
            // The answer names the block and the command that owns it: the client trusts the release only then.
            return BlockAnswer(new(owningOperationId, released.VehicleId, "Released", blockId, null));
        }
    }

    private static IResult BlockAnswer(BlockResult outcome)
    {
        return Results.Json(
            new
            {
                operationId = outcome.OperationId,
                vehicleId = outcome.VehicleId,
                status = outcome.Status,
                blockId = outcome.BlockId,
                errorCode = outcome.ErrorCode,
            }
        );
    }

    private static Guid? OptionalGuid(JsonElement body, string name)
    {
        return body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetGuid()
            : null;
    }
}
