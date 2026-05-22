namespace Warehouse.ServiceModel.DTOs.Production;

/// <summary>
/// Represents a production order line with planned and actual progress.
/// </summary>
public sealed record ProductionOrderLineDto
{
    /// <summary>
    /// Gets the line ID.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Gets the parent production order ID.
    /// </summary>
    public required int ProductionOrderId { get; init; }

    /// <summary>
    /// Gets the line kind (Input or Output).
    /// </summary>
    public required string LineKind { get; init; }

    /// <summary>
    /// Gets the product ID.
    /// </summary>
    public required int ProductId { get; init; }

    /// <summary>
    /// Gets the planned quantity.
    /// </summary>
    public required decimal PlannedQuantity { get; init; }

    /// <summary>
    /// Gets the cumulative consumed quantity (for Input lines).
    /// </summary>
    public required decimal ConsumedQuantity { get; init; }

    /// <summary>
    /// Gets the cumulative produced quantity (for the Output line).
    /// </summary>
    public required decimal ProducedQuantity { get; init; }

    /// <summary>
    /// Gets the optional notes.
    /// </summary>
    public string? Notes { get; init; }
}
