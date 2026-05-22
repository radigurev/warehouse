namespace Warehouse.ServiceModel.DTOs.Inventory;

/// <summary>
/// Full bill-of-materials representation returned by Inventory.API <c>GET /api/v1/bom/{id}</c>.
/// Used by cross-service consumers (e.g., Production.API) to resolve a BOM by its primary key.
/// </summary>
public sealed record BomDetailDto
{
    /// <summary>
    /// Gets the BOM ID.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Gets the parent product ID.
    /// </summary>
    public required int ParentProductId { get; init; }

    /// <summary>
    /// Gets the parent product name.
    /// </summary>
    public required string ParentProductName { get; init; }

    /// <summary>
    /// Gets the optional BOM name.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets whether this BOM is active.
    /// </summary>
    public required bool IsActive { get; init; }

    /// <summary>
    /// Gets the UTC creation timestamp.
    /// </summary>
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>
    /// Gets the BOM component lines.
    /// </summary>
    public required IReadOnlyList<BomLineDto> Lines { get; init; }
}
