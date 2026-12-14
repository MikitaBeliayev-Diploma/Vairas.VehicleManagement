namespace Vairas.VehicleManagement.Integrations;

public sealed class SchedulingBlockClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    IOptions<DependencyOptions> dependencies,
    IOptions<SchedulingOptions> scheduling
) : DependencyClient(http, tokens), ISchedulingBlockClient
{
    public bool Enabled => scheduling.Value.Enabled;

    public async Task<BlockResult?> FindOutcomeAsync(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        RequireEnabled();
        using var response = await SendAsync(
            dependencies.Value.SchedulingBaseUrl,
            string.Format(
                CultureInfo.InvariantCulture,
                IntegrationConstants.VehicleBlockOutcomePathFormat,
                operationId,
                schoolId
            ),
            null,
            ct
        );
        return response.StatusCode == HttpStatusCode.NotFound ? null : await ReadAsync<BlockResult>(response, ct);
    }

    public async Task<BlockResult> BlockAsync(Guid schoolId, Guid operationId, Guid vehicleId, CancellationToken ct)
    {
        RequireEnabled();
        using var response = await SendAsync(
            dependencies.Value.SchedulingBaseUrl,
            IntegrationConstants.VehicleBlocksPath,
            new
            {
                schoolId,
                operationId,
                vehicleId,
                reason = IntegrationConstants.VehicleBlockReason,
                conflictPolicy = IntegrationConstants.VehicleBlockConflictPolicy,
            },
            ct
        );
        // A conflict is not a refusal yet: the answer is whatever Scheduling has stored for this operation.
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            return await FindOutcomeAsync(schoolId, operationId, ct)
                ?? throw new ServiceUnavailableException(ErrorMessages.BlockOutcomeUnknown);
        }

        return await ReadAsync<BlockResult>(response, ct);
    }

    public async Task<BlockResult> ReleaseAsync(
        Guid schoolId,
        Guid blockId,
        Guid owningOperationId,
        Guid releaseOperationId,
        string reason,
        CancellationToken ct
    )
    {
        RequireEnabled();
        using var response = await SendAsync(
            dependencies.Value.SchedulingBaseUrl,
            string.Format(CultureInfo.InvariantCulture, IntegrationConstants.VehicleBlockReleasePathFormat, blockId),
            new
            {
                schoolId,
                operationId = owningOperationId,
                releaseOperationId,
                reason,
            },
            ct
        );
        var result = await ReadAsync<BlockResult>(response, ct);
        if (result.OperationId != owningOperationId || result.BlockId != blockId)
        {
            throw new ServiceUnavailableException(ErrorMessages.BlockReleaseUncertain);
        }

        return result with
        {
            OperationId = releaseOperationId,
        };
    }

    private void RequireEnabled()
    {
        if (!Enabled)
        {
            throw new ServiceUnavailableException(ErrorMessages.SchedulingNotConnected);
        }
    }
}
