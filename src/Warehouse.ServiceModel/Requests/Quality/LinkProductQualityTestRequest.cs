namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for linking a quality test to a product via
/// <c>POST /api/v1/products/{productId}/quality-tests</c> (CHG-FEAT-010).
/// </summary>
public sealed record LinkProductQualityTestRequest
{
    /// <summary>Gets the quality test identifier (must reference an Active <c>QualityTest</c>).</summary>
    public required int QualityTestId { get; init; }

    /// <summary>
    /// Gets the trigger scope at which the requirement applies. Must be one of
    /// <c>GoodsReceipt</c>, <c>ProductionOutput</c>, or <c>Both</c> (case-sensitive).
    /// </summary>
    public required string RequiredOn { get; init; }
}
