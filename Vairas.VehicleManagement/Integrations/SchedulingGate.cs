namespace Vairas.VehicleManagement.Integrations;

public sealed class SchedulingGate(
    IDependencyTransport transport,
    IOptions<DependencyOptions> dependenciesSettings,
    IOptions<SchedulingOptions> optionsSettings
) : ISchedulingBlockClient
{
    private readonly SchedulingOptions options = optionsSettings.Value;
    private readonly DependencyOptions dependencies = dependenciesSettings.Value;
    public bool Enabled => options.Enabled;

    public async Task<BlockResult?> FindOutcomeAsync(Guid school, Guid operation, CancellationToken ct)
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
            return await FindOutcomeAsync(school, operation, ct)
                ?? throw new ServiceUnavailableException(ErrorMessages.BlockOutcomeUnknown);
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
            throw new ServiceUnavailableException(ErrorMessages.BlockReleaseUncertain);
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
            throw new ServiceUnavailableException(ErrorMessages.SchedulingNotConnected);
        }
    }

    private static async Task<BlockResult> Read(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new ServiceUnavailableException();
        }

        try
        {
            return await response.Content.ReadFromJsonAsync<BlockResult>(StoredJson.Options, ct)
                ?? throw new ServiceUnavailableException();
        }
        catch (JsonException)
        {
            throw new ServiceUnavailableException();
        }
    }
}
