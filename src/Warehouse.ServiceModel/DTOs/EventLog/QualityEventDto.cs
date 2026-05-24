namespace Warehouse.ServiceModel.DTOs.EventLog;

/// <summary>
/// DTO for Quality domain operations events with quality-specific fields.
/// </summary>
public sealed record QualityEventDto : OperationsEventDto
{
    /// <summary>
    /// Gets the denormalized inspection-order number for display.
    /// </summary>
    public string? InspectionOrderNumber { get; init; }

    /// <summary>
    /// Gets the denormalized quality-test code for display.
    /// </summary>
    public string? QualityTestCode { get; init; }
}
