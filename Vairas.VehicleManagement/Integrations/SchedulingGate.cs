using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Vairas.VehicleManagement.Business;
using Vairas.VehicleManagement.Configuration.Options;

namespace Vairas.VehicleManagement.Integrations;

public sealed class SchedulingGate(
    IDependencyTransport transport,
    IOptions<DependencyOptions> dependenciesSettings,
    IOptions<SchedulingOptions> optionsSettings
) : ISchedulingGate
{
    private readonly SchedulingOptions options = optionsSettings.Value;
    private readonly DependencyOptions dependencies = dependenciesSettings.Value;
    public bool Enabled => options.Enabled;

    public async Task<BlockResult?> OutcomeAsync(Guid school, Guid operation, CancellationToken ct)
    {
        RequireEnabled();
        using var response = await transport.RequestAsync(
            dependencies.SchedulingBaseUrl,
            $"internal/v1/vehicle-blocks/by-operation/{operation:D}?schoolId={school:D}",
            null,
            ct
        );
        return response.StatusCode == HttpStatusCode.NotFound ? null : await Read(response, ct);
    }

    public async Task<BlockResult> BlockAsync(Guid school, Guid operation, Guid vehicle, CancellationToken ct)
    {
        RequireEnabled();
        using var response = await transport.RequestAsync(
            dependencies.SchedulingBaseUrl,
            "internal/v1/vehicle-blocks",
            new
            {
                schoolId = school,
                operationId = operation,
                vehicleId = vehicle,
                reason = "Deactivation",
                conflictPolicy = "RejectIfFutureBookings",
            },
            ct
        );
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            return await OutcomeAsync(school, operation, ct) ?? throw VehicleErrors.Dependency("BLOCK_OUTCOME_UNKNOWN");
        }

        return await Read(response, ct);
    }

    public async Task<BlockResult> ReleaseAsync(
        Guid school,
        Guid block,
        Guid owningOperation,
        Guid releaseOperation,
        string reason,
        CancellationToken ct
    )
    {
        RequireEnabled();
        using var response = await transport.RequestAsync(
            dependencies.SchedulingBaseUrl,
            $"internal/v1/vehicle-blocks/{block:D}/release",
            new
            {
                schoolId = school,
                operationId = owningOperation,
                releaseOperationId = releaseOperation,
                reason,
            },
            ct
        );
        var result = await Read(response, ct);
        if (result.OperationId != owningOperation || result.BlockId != block)
        {
            throw VehicleErrors.Dependency("BLOCK_RELEASE_UNCERTAIN");
        }

        return result with
        {
            OperationId = releaseOperation,
        };
    }

    private void RequireEnabled()
    {
        if (!Enabled)
        {
            throw VehicleErrors.Dependency("SCHEDULING_INTEGRATION_NOT_READY");
        }
    }

    private static async Task<BlockResult> Read(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw VehicleErrors.Dependency();
        }

        try
        {
            return await response.Content.ReadFromJsonAsync<BlockResult>(VehicleRules.Json, ct)
                ?? throw VehicleErrors.Dependency();
        }
        catch (JsonException)
        {
            throw VehicleErrors.Dependency();
        }
    }
}
