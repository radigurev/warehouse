namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published when a single goods receipt line is accepted: from quarantine, or at inspection after its receipt was completed.
/// Event naming: Purchasing.GoodsReceiptLine.Accepted.
/// </summary>
public sealed record GoodsReceiptLineAcceptedEvent : ICorrelatedEvent
{
    /// <summary>
    /// Gets the goods receipt ID.
    /// </summary>
    public required int GoodsReceiptId { get; init; }

    /// <summary>
    /// Gets the goods receipt line ID.
    /// </summary>
    public required int GoodsReceiptLineId { get; init; }

    /// <summary>
    /// Gets the product ID.
    /// </summary>
    public required int ProductId { get; init; }

    /// <summary>
    /// Gets the warehouse ID.
    /// </summary>
    public required int WarehouseId { get; init; }

    /// <summary>
    /// Gets the optional location ID.
    /// </summary>
    public int? LocationId { get; init; }

    /// <summary>
    /// Gets the accepted quantity.
    /// </summary>
    public required decimal Quantity { get; init; }

    /// <summary>
    /// Gets the batch number.
    /// </summary>
    public string? BatchNumber { get; init; }

    /// <summary>
    /// Gets the manufacturing date.
    /// </summary>
    public DateOnly? ManufacturingDate { get; init; }

    /// <summary>
    /// Gets the expiry date.
    /// </summary>
    public DateOnly? ExpiryDate { get; init; }

    /// <summary>
    /// Gets the purchase order number for movement reference traceability.
    /// </summary>
    public required string PurchaseOrderNumber { get; init; }

    /// <summary>
    /// Gets the goods receipt number for movement notes traceability.
    /// </summary>
    public required string GoodsReceiptNumber { get; init; }

    /// <summary>
    /// Gets the supplier ID, or null when it is not known.
    /// </summary>
    public int? SupplierId { get; init; }

    /// <summary>
    /// Gets the unit price of the purchase order line, or null when it is not known.
    /// </summary>
    public decimal? UnitPrice { get; init; }

    /// <summary>
    /// Gets the product code, or null when the product cannot be looked up.
    /// </summary>
    public string? ProductCode { get; init; }

    /// <summary>
    /// Gets the product name, or null when the product cannot be looked up.
    /// </summary>
    public string? ProductName { get; init; }

    /// <summary>
    /// Gets whether the goods receipt was already completed when the line was accepted.
    /// </summary>
    public bool ReceiptCompleted { get; init; }

    /// <summary>
    /// Gets the user who accepted the line.
    /// </summary>
    public required int AcceptedByUserId { get; init; }

    /// <summary>
    /// Gets the UTC timestamp when the line was accepted.
    /// </summary>
    public required DateTime AcceptedAtUtc { get; init; }

    /// <summary>
    /// Gets the correlation ID from the originating HTTP request.
    /// </summary>
    public string? CorrelationId { get; set; }
}
