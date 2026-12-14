if (args.Contains("--provision"))
{
    await DatabaseProvisioning.ProvisionAsync();
    return;
}
if (args.Contains("--migrate"))
{
    await DatabaseMigration.MigrateAsync();
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddJsonLogging();

// A missing or blank connection string stops the service at startup, not at the first query.
var connectionString = builder.Configuration.GetConnectionString(ConfigurationConstants.ConnectionStringName);
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"Connection string '{ConfigurationConstants.ConnectionStringName}' is not configured."
    );
}

builder.Services.AddBusiness().AddPersistence(connectionString).AddApi(builder.Configuration);

var app = builder.Build();

// Fail fast: the category catalogue is loaded and verified before the first request.
_ = app.Services.GetRequiredService<ICategoryCatalogue>();

app.UseMiddleware<CorrelationMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(context =>
    context.HttpContext.WriteProblemAsync(
        context.HttpContext.Response.StatusCode,
        ApiErrorCodes.HttpError,
        ApiConstants.RequestNotCompletedTitle
    )
);
app.UseAuthentication();
app.UseMiddleware<ReadPreviewDelegationMiddleware>();
app.UseAuthorization();
app.MapControllers();
app.MapServiceHealthChecks();
app.MapOpenApiDocument();
app.Run();

public partial class Program;
