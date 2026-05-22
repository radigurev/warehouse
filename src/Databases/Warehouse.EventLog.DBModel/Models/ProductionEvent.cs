namespace Warehouse.EventLog.DBModel.Models;

/// <summary>
/// Operations event for the Production domain.
/// Extends the base with production-specific fields.
/// </summary>
public class ProductionEvent : OperationsEvent
{
    /// <summary>
    /// Gets or sets the denormalized MO number for display.
    /// </summary>
    public string? MoNumber { get; set; }

    /// <summary>
    /// Gets or sets the denormalized work-center name for display.
    /// </summary>
    public string? WorkCenterName { get; set; }
}
