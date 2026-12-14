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

var connectionString = builder.Configuration.GetConnectionString("VehicleManagement")
    ?? throw new InvalidOperationException("Connection string 'VehicleManagement' is not configured.");
builder
    .Services.AddBusiness()
    .AddPersistence(connectionString)
    .AddVehicleOptions(builder.Configuration)
    .AddStrictJsonSerialization()
    .AddExceptionHandling()
    .AddOpenApiDocument()
    .AddVehicleServices()
    .AddDependencyHttpClients()
    .AddMessageBroker()
    .AddBearerAuthentication()
    .AddEntryAuthorization()
    .AddServiceHealthChecks()
    .AddServiceTelemetry(builder.Configuration);

var app = builder.Build();

// Fail fast: the category catalogue is loaded and verified before the first request.
_ = app.Services.GetRequiredService<ICategoryCatalogue>();

app.UseMiddleware<CorrelationMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(status =>
    status.HttpContext.WriteProblemAsync(
        status.HttpContext.Response.StatusCode,
        ApiErrorCodes.HttpError,
        "The request could not be completed."
    )
);
app.UseAuthentication();

// A token delegated to the assistant may only read the school's vehicle list (ReadPreviewV1, get_school_resources).
app.Use(
    (http, next) =>
        Vairas.VehicleManagement.Security.Delegation.ReadPreviewDelegation.EnforceAsync(
            http,
            next,
            "vehicle-management"
        )
);
app.UseAuthorization();
app.MapControllers();
app.MapServiceHealthChecks();
app.MapOpenApiDocument();
app.Run();

public partial class Program;
