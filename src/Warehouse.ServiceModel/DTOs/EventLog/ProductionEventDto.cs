namespace Warehouse.ServiceModel.DTOs.EventLog;

/// <summary>
/// DTO for Production domain operations events with production-specific fields.
/// </summary>
public sealed record ProductionEventDto : OperationsEventDto
{
    /// <summary>
    /// Gets the denormalized MO number for display.
    /// </summary>
    public string? MoNumber { get; init; }

    /// <summary>
    /// Gets the denormalized work-center name for display.
    /// </summary>
    public string? WorkCenterName { get; init; }
}
