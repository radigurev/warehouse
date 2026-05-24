namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for updating inspection order header fields (Draft only).
/// </summary>
public sealed record UpdateInspectionOrderRequest
{
    /// <summary>Gets the updated warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the optional updated notes.</summary>
    public string? Notes { get; init; }
}
