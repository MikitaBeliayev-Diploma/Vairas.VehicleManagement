namespace Vairas.VehicleManagement.Constants;

/// <summary>
/// Names under which the host reports traces. The name of the service's own source and meter and the names of its
/// metrics belong to the business layer, which creates them (<see cref="VehicleTelemetry"/>).
/// </summary>
public static class TelemetryConstants
{
    public const string ServiceBusSource = "Azure.Messaging.ServiceBus.*";

    public const string SagaStepActivity = "vehicle.saga.step";
    public const string OperationIdTag = "operation.id";
}
