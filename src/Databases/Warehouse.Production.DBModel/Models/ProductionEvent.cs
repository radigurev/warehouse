using Warehouse.Common.Interfaces;

namespace Warehouse.Production.DBModel.Models;

/// <summary>
/// Immutable audit record for production operations events.
/// <para>Conforms to ISA-95 Operations Event Model.</para>
/// </summary>
public sealed class ProductionEvent : IEntity
{
    /// <summary>
    /// Gets or sets the auto-incrementing primary key.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the event type (e.g., ProductionOrderCreated, MaterialConsumed).
    /// </summary>
    public required string EventType { get; set; }

    /// <summary>
    /// Gets or sets the entity type (e.g., ProductionOrder, MaterialConsumption).
    /// </summary>
    public required string EntityType { get; set; }

    /// <summary>
    /// Gets or sets the affected entity ID.
    /// </summary>
    public int EntityId { get; set; }

    /// <summary>
    /// Gets or sets the user ID (cross-schema ref to auth.Users).
    /// </summary>
    public int UserId { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp when the event occurred.
    /// </summary>
    public DateTime OccurredAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the denormalized MO number for display.
    /// </summary>
    public string? MoNumber { get; set; }

    /// <summary>
    /// Gets or sets the denormalized work-center name for display.
    /// </summary>
    public string? WorkCenterName { get; set; }

    /// <summary>
    /// Gets or sets the correlation ID from the originating HTTP request.
    /// </summary>
    public string? CorrelationId { get; set; }

    /// <summary>
    /// Gets or sets the optional JSON payload.
    /// </summary>
    public string? Payload { get; set; }
}
