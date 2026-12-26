namespace Vairas.VehicleManagement.Business.Dtos;

/// <summary>One page of vehicles; <see cref="NextCursor"/> is null on the last page.</summary>
public sealed record VehicleListDto(IReadOnlyList<VehicleDto> Items, Guid? NextCursor);
