namespace Warehouse.ServiceModel.Responses.Quality;

/// <summary>
/// Response payload of <c>GET /api/v1/quality-holds/active-check?warehouseId=&amp;productId=</c>.
/// Always returned with HTTP 200 regardless of whether matching holds exist — an empty result
/// is represented by <see cref="HasActiveHold"/> = false / <see cref="ActiveHoldCount"/> = 0 /
/// empty <see cref="Holds"/>. Per CHG-FEAT-009 §2.1 / §7.1.
/// </summary>
public sealed record ActiveHoldsResponse
{
    /// <summary>Gets the warehouse identifier echoed back from the query string.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the product identifier echoed back from the query string.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets a flag indicating whether at least one active hold matches the query.</summary>
    public required bool HasActiveHold { get; init; }

    /// <summary>Gets the count of matched active holds (equals <see cref="Holds"/>.Count).</summary>
    public required int ActiveHoldCount { get; init; }

    /// <summary>Gets the summary projections of every matched active hold.</summary>
    public required IReadOnlyList<ActiveHoldSummary> Holds { get; init; }
}
