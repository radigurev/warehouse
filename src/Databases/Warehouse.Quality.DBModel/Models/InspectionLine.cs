using Warehouse.Common.Interfaces;

namespace Warehouse.Quality.DBModel.Models;

/// <summary>
/// Represents a single inspection line on an <see cref="InspectionOrder"/>: a (QualityTest, Product,
/// Batch?) tuple plus the sampled quantity. Tests are executed against this line via
/// <see cref="TestExecution"/> rows.
/// </summary>
public sealed class InspectionLine : IEntity
{
    /// <summary>Gets or sets the auto-incrementing primary key.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the parent inspection order ID.</summary>
    public int InspectionOrderId { get; set; }

    /// <summary>Gets or sets the foreign key to the quality test definition.</summary>
    public int QualityTestId { get; set; }

    /// <summary>Gets or sets the snapshotted quality-test code (denormalized).</summary>
    public required string QualityTestCode { get; set; }

    /// <summary>Gets or sets the snapshotted quality-test version.</summary>
    public int QualityTestVersion { get; set; }

    /// <summary>Gets or sets the snapshotted measurement kind (Numeric, Boolean, Visual).</summary>
    public required string MeasurementKind { get; set; }

    /// <summary>Gets or sets the product ID (cross-schema ref to inventory.Products).</summary>
    public int ProductId { get; set; }

    /// <summary>Gets or sets the optional batch ID (cross-schema ref to inventory.Batches).</summary>
    public int? BatchId { get; set; }

    /// <summary>Gets or sets the optional storage location ID (cross-schema ref).</summary>
    public int? LocationId { get; set; }

    /// <summary>Gets or sets the sampled quantity (decimal(18,4); 0 = 100% inspection).</summary>
    public decimal SampledQuantity { get; set; }

    /// <summary>Gets or sets the execution status (Pending, InProgress, Completed).</summary>
    public required string ExecutionStatus { get; set; }

    /// <summary>Gets or sets the latest line result (Pending, Passed, Failed, Inconclusive).</summary>
    public required string LineResult { get; set; }

    /// <summary>Gets or sets the optional line notes (max 500 characters).</summary>
    public string? Notes { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Gets or sets the user who added this line.</summary>
    public int CreatedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC modification timestamp.</summary>
    public DateTime? ModifiedAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who last modified this line.</summary>
    public int? ModifiedByUserId { get; set; }

    /// <summary>Gets or sets the navigation reference to the parent inspection order.</summary>
    public InspectionOrder InspectionOrder { get; set; } = null!;

    /// <summary>Gets or sets the navigation collection of test executions for this line.</summary>
    public ICollection<TestExecution> TestExecutions { get; set; } = [];
}
