namespace Vairas.VehicleManagement.Tests.Security.Actors;

[TestFixture, Category("Unit")]
public sealed class VehicleActorFactoryTests
{
    [Test]
    public async Task Canonical_UserId_is_resolved_instead_of_treating_IdentityId_as_UserId()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 24, 10, 0, 0, TimeSpan.Zero));
        var identity = Guid.NewGuid();
        var session = Guid.NewGuid();
        var user = Guid.NewGuid();
        var until = clock.GetUtcNow().AddMinutes(5);
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim("sub", identity.ToString()), new Claim("sid", session.ToString())], "User")
        );
        var authentication = new Mock<IAuthenticationService>();
        authentication
            .Setup(x => x.AuthenticateAsync(It.IsAny<HttpContext>(), It.IsAny<string?>()))
            .ReturnsAsync(AuthenticateResult.Success(new(principal, "User")));
        using var services = new ServiceCollection().AddSingleton(authentication.Object).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Headers.Authorization = "Bearer synthetic-user-token";

        // Answers the typed clients over HTTP as Authentication and User Management would. It also issues the
        // workload token those clients ask for first.
        var badSession = false;
        var active = true;
        var transport = DependencyTransport.Answering(request =>
        {
            var route = request.RequestUri!.AbsolutePath;
            if (route.EndsWith("connect/token", StringComparison.Ordinal))
            {
                return DependencyTransport.Json(
                    "{\"access_token\":\"synthetic-token\",\"token_type\":\"Bearer\",\"expires_in\":300}"
                );
            }

            var json = route.EndsWith("sessions/validate", StringComparison.Ordinal)
                ? JsonSerializer.Serialize(
                    new
                    {
                        active,
                        identityId = badSession ? Guid.NewGuid() : identity,
                        sessionId = session,
                        validUntil = until,
                    }
                )
                : JsonSerializer.Serialize(new { userId = user, status = "Active" });
            if (route.EndsWith("users/me", StringComparison.Ordinal))
            {
                Assert.That(request.Headers.Authorization?.Parameter, Is.EqualTo("synthetic-user-token"));
            }

            return DependencyTransport.Json(json);
        });
        using var client = new HttpClient(transport);
        var dependencies = Options.Create(new DependencyOptions());
        using var tokens = new WorkloadTokenProvider(DependencyTransport.FactoryOf(client), dependencies, clock);
        // The factory only asks the authorization service whether the session is still valid; the neighbour
        // clients behind it must not be called.
        var authorization = new VehicleAuthorizationService(
            new Mock<ISchoolAuthorityClient>(MockBehavior.Strict).Object,
            new Mock<IUserProfileClient>(MockBehavior.Strict).Object,
            clock
        );
        var factory = new VehicleActorFactory(
            new AuthSessionClient(client, tokens, dependencies, clock),
            new SelfProfileClient(client, tokens, dependencies),
            authorization,
            clock
        );
        Assert.That((await factory.CreateAsync(http, default)).UserId, Is.EqualTo(user));
        badSession = true;
        Assert.ThrowsAsync<ServiceUnavailableException>(async () => await factory.CreateAsync(http, default));
        badSession = false;
        active = false;
        Assert.ThrowsAsync<UnauthorizedException>(async () => await factory.CreateAsync(http, default));
    }
}
