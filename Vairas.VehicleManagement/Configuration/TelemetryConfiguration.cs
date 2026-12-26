namespace Vairas.VehicleManagement.Configuration;

public static class TelemetryConfiguration
{
    public static IServiceCollection AddServiceTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        // Service Bus publish and process spans join the trace of the operation that caused the message.
        AppContext.SetSwitch("Azure.Experimental.EnableActivitySource", true);
        var telemetry = services
            .AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(VehicleTelemetry.Name))
            .WithTracing(tracing =>
                tracing
                    .AddSource(VehicleTelemetry.Name)
                    .AddSource(TelemetryConstants.ServiceBusSource)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
            )
            .WithMetrics(metrics =>
                metrics.AddMeter(VehicleTelemetry.Name).AddAspNetCoreInstrumentation().AddHttpClientInstrumentation()
            );
        if (!string.IsNullOrWhiteSpace(configuration[ConfigurationConstants.OtlpEndpointKey]))
        {
            telemetry.UseOtlpExporter();
        }

        return services;
    }
}
