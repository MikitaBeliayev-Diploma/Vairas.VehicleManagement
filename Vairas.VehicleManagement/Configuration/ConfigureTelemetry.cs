using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Vairas.VehicleManagement.Business;

namespace Vairas.VehicleManagement.Configuration;

public static class ConfigureTelemetry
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
                    .AddSource("Azure.Messaging.ServiceBus.*")
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
            )
            .WithMetrics(metrics =>
                metrics.AddMeter(VehicleTelemetry.Name).AddAspNetCoreInstrumentation().AddHttpClientInstrumentation()
            );
        if (!string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            telemetry.UseOtlpExporter();
        }

        return services;
    }
}
