namespace Warehouse.ServiceModel.DTOs.Quality;

/// <summary>
/// Lightweight DTO representation of an inspection order (used in listings).
/// </summary>
public sealed record InspectionOrderDto
{
    /// <summary>Gets the inspection order ID.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the inspection order number.</summary>
    public required string InspectionOrderNumber { get; init; }

    /// <summary>Gets the trigger source.</summary>
    public required string TriggerSource { get; init; }

    /// <summary>Gets the optional source reference type.</summary>
    public string? SourceReferenceType { get; init; }

    /// <summary>Gets the optional source reference ID.</summary>
    public int? SourceReferenceId { get; init; }

    /// <summary>Gets the optional source reference number.</summary>
    public string? SourceReferenceNumber { get; init; }

    /// <summary>Gets the warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the current status.</summary>
    public required string Status { get; init; }

    /// <summary>Gets the aggregate result.</summary>
    public required string AggregateResult { get; init; }

    /// <summary>Gets the UTC creation timestamp.</summary>
    public required DateTime CreatedAtUtc { get; init; }
}
