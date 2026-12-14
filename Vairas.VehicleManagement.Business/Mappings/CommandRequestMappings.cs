namespace Vairas.VehicleManagement.Business.Mappings;

public static class CommandRequestMappings
{
    /// <summary>The result saved when the command ran the first time, marked as a repetition.</summary>
    public static VehicleMutationDto ToReplayedDto(this CommandRequest request)
    {
        var saved = JsonSerializer.Deserialize<VehicleMutationDto>(request.ResponseJson!, StoredJson.Options)
            ?? throw new ServiceUnavailableException();
        return saved with { Replayed = true };
    }
}
