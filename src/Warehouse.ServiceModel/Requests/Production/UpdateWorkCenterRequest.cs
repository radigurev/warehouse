namespace Warehouse.ServiceModel.Requests.Production;

/// <summary>
/// Request payload for updating an existing work center (code is immutable).
/// </summary>
public sealed record UpdateWorkCenterRequest
{
    /// <summary>Gets the work-center name (1-200 chars).</summary>
    public required string Name { get; init; }

    /// <summary>Gets the warehouse ID this work center belongs to.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the optional description (max 1000 chars).</summary>
    public string? Description { get; init; }

    /// <summary>Gets the optional capacity-per-hour (must be >= 0 when provided).</summary>
    public decimal? CapacityPerHour { get; init; }

    /// <summary>Gets the optional notes (max 2000 chars).</summary>
    public string? Notes { get; init; }
}
