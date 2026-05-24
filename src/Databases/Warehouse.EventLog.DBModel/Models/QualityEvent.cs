namespace Warehouse.EventLog.DBModel.Models;

/// <summary>
/// Operations event for the Quality domain.
/// Extends the base with quality-specific denormalized fields.
/// </summary>
public class QualityEvent : OperationsEvent
{
    /// <summary>
    /// Gets or sets the denormalized inspection-order number for display.
    /// </summary>
    public string? InspectionOrderNumber { get; set; }

    /// <summary>
    /// Gets or sets the denormalized quality-test code for display.
    /// </summary>
    public string? QualityTestCode { get; set; }
}
