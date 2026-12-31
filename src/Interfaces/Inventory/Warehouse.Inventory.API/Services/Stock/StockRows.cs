using Warehouse.Inventory.DBModel.Models;

namespace Warehouse.Inventory.API.Services.Stock;

/// <summary>
/// Orders the stock rows of a product.
/// </summary>
internal static class StockRows
{
    /// <summary>
    /// Sorts the rows by earliest expiry first, with expired batches last.
    /// </summary>
    public static IOrderedEnumerable<StockLevel> InTakingOrder(this IEnumerable<StockLevel> rows, DateOnly today) =>
        rows.OrderBy(row => row.Batch?.ExpiryDate < today)
            .ThenBy(row => row.Batch?.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(row => row.Id == 0 ? int.MaxValue : row.Id);
}
