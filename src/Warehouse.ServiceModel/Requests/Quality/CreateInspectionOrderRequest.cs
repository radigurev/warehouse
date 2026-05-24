namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for creating a new inspection order.
/// </summary>
public sealed record CreateInspectionOrderRequest
{
    /// <summary>Gets the trigger source (Manual, GoodsReceipt, ProductionOutput).</summary>
    public required string TriggerSource { get; init; }

    /// <summary>Gets the optional source reference type (required when TriggerSource != Manual).</summary>
    public string? SourceReferenceType { get; init; }

    /// <summary>Gets the optional source reference ID.</summary>
    public int? SourceReferenceId { get; init; }

    /// <summary>Gets the optional source reference number for display.</summary>
    public string? SourceReferenceNumber { get; init; }

    /// <summary>Gets the warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the optional notes (max 2000 characters).</summary>
    public string? Notes { get; init; }

    /// <summary>Gets the optional initial inspection lines to create together with the order.</summary>
    public IReadOnlyList<AddInspectionLineRequest>? Lines { get; init; }
}
