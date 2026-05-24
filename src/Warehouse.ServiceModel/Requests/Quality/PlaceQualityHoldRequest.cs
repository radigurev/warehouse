namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for placing a new quality hold.
/// </summary>
public sealed record PlaceQualityHoldRequest
{
    /// <summary>Gets the product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the batch ID.</summary>
    public required int BatchId { get; init; }

    /// <summary>Gets the warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the optional storage location ID (narrows the hold to a single bin).</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the reason text (1–200 characters).</summary>
    public required string Reason { get; init; }

    /// <summary>Gets the optional inspection-order back-reference.</summary>
    public int? InspectionOrderId { get; init; }

    /// <summary>Gets the optional notes (max 2000 characters).</summary>
    public string? Notes { get; init; }
}
