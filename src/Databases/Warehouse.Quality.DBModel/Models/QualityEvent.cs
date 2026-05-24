using Warehouse.Common.Interfaces;

namespace Warehouse.Quality.DBModel.Models;

/// <summary>
/// Immutable audit record for quality operations events. Mirrors the Production / Purchase
/// event pattern: persisted locally and republished as <c>QualityEventOccurredEvent</c> for the
/// centralized EventLog service (SDD-EVTLOG-001).
/// </summary>
public sealed class QualityEvent : IEntity
{
    /// <summary>Gets or sets the auto-incrementing primary key.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the event type (e.g., InspectionOrderCreated, TestExecuted).</summary>
    public required string EventType { get; set; }

    /// <summary>Gets or sets the entity type (e.g., InspectionOrder, QualityTest, QualityHold).</summary>
    public required string EntityType { get; set; }

    /// <summary>Gets or sets the affected entity ID.</summary>
    public int EntityId { get; set; }

    /// <summary>Gets or sets the user ID (cross-schema ref to auth.Users).</summary>
    public int UserId { get; set; }

    /// <summary>Gets or sets the UTC timestamp when the event occurred.</summary>
    public DateTime OccurredAtUtc { get; set; }

    /// <summary>Gets or sets the optional denormalized inspection-order number for display.</summary>
    public string? InspectionOrderNumber { get; set; }

    /// <summary>Gets or sets the optional denormalized quality-test code for display.</summary>
    public string? QualityTestCode { get; set; }

    /// <summary>Gets or sets the correlation ID from the originating HTTP request.</summary>
    public string? CorrelationId { get; set; }

    /// <summary>Gets or sets the optional JSON payload snapshot.</summary>
    public string? Payload { get; set; }
}
