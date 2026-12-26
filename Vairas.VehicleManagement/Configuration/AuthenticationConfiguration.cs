namespace Vairas.VehicleManagement.Configuration;

/// <summary>Route-specific bearer authentication: user tokens for public routes, workload tokens for /internal.</summary>
public static class AuthenticationConfiguration
{
    public static IServiceCollection AddBearerAuthentication(this IServiceCollection services)
    {
        services
            .AddAuthentication(SecurityConstants.EntryScheme)
            .AddPolicyScheme(SecurityConstants.EntryScheme, "Route-specific bearer authentication", options =>
                options.ForwardDefaultSelector = http =>
                    http.Request.Path.StartsWithSegments(ApiConstants.InternalRoutePrefix)
                        ? SecurityConstants.WorkloadScheme
                        : SecurityConstants.UserScheme
            )
            .AddJwtBearer(SecurityConstants.UserScheme, _ => { })
            .AddJwtBearer(SecurityConstants.WorkloadScheme, _ => { });
        services
            .AddOptions<JwtBearerOptions>(SecurityConstants.UserScheme)
            .Configure<IOptions<JwtOptions>>(
                (bearer, jwt) => Configure(bearer, jwt.Value, jwt.Value.UserAudience, user: true)
            );
        services
            .AddOptions<JwtBearerOptions>(SecurityConstants.WorkloadScheme)
            .Configure<IOptions<JwtOptions>>(
                (bearer, jwt) => Configure(bearer, jwt.Value, jwt.Value.WorkloadAudience, user: false)
            );
        return services;
    }

    private static void Configure(JwtBearerOptions options, JwtOptions settings, string audience, bool user)
    {
        options.Authority = settings.Authority;
        options.Audience = audience;
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = true;
        options.TokenValidationParameters = new()
        {
            ValidateIssuer = true,
            ValidIssuer = settings.Issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            NameClaimType = SecurityConstants.SubjectClaim,
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (user && context.Request.Path.StartsWithSegments(ApiConstants.InternalRoutePrefix))
                {
                    var delegated = context.Request.Headers[ApiConstants.UserAuthorizationHeader].ToString();
                    // A missing delegation header must never fall back to the workload bearer token.
                    if (!delegated.StartsWith(SecurityConstants.BearerPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        context.NoResult();
                    }
                    else
                    {
                        context.Token = delegated[SecurityConstants.BearerPrefix.Length..];
                    }
                }
                return Task.CompletedTask;
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.WWWAuthenticate = SecurityConstants.BearerScheme;
                await context.HttpContext.WriteProblemAsync(
                    StatusCodes.Status401Unauthorized,
                    ApiErrorCodes.AuthenticationRequired,
                    ApiConstants.AuthenticationRequiredTitle
                );
            },
            OnForbidden = context =>
                context.HttpContext.WriteProblemAsync(
                    StatusCodes.Status403Forbidden,
                    ApiErrorCodes.AccessDenied,
                    ApiConstants.AccessDeniedTitle
                ),
        };
    }
}
