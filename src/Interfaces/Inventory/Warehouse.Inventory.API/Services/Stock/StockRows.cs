using Microsoft.EntityFrameworkCore;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;

namespace Warehouse.Inventory.API.Services.Stock;

/// <summary>
/// Loads and orders the stock rows of a place and splits a quantity difference over them.
/// </summary>
internal static class StockRows
{
    /// <summary>
    /// Loads all stock rows of a place, including rows changed or added earlier in the same request.
    /// </summary>
    public static async Task<List<StockLevel>> LoadStockRowsAsync(
        this InventoryDbContext context,
        int productId,
        int warehouseId,
        int? locationId,
        CancellationToken cancellationToken)
    {
        await context.StockLevels
            .Include(s => s.Batch)
            .Where(s =>
                s.ProductId == productId &&
                s.WarehouseId == warehouseId &&
                s.LocationId == locationId)
            .LoadAsync(cancellationToken)
            .ConfigureAwait(false);

        return context.StockLevels.Local
            .Where(s =>
                s.ProductId == productId &&
                s.WarehouseId == warehouseId &&
                s.LocationId == locationId)
            .ToList();
    }

    /// <summary>
    /// Sorts the rows by earliest expiry first, with expired batches last.
    /// </summary>
    public static IOrderedEnumerable<StockLevel> InTakingOrder(this IEnumerable<StockLevel> rows, DateOnly today) =>
        rows.OrderBy(row => row.Batch?.ExpiryDate < today)
            .ThenBy(row => row.Batch?.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(row => row.Id == 0 ? int.MaxValue : row.Id);

    /// <summary>
    /// Returns each row's change: rows below zero rise to zero, a remaining shortage follows the taking order, a remaining surplus goes to the newest batch.
    /// </summary>
    public static Dictionary<StockLevel, decimal> SplitDifference(
        this IReadOnlyCollection<StockLevel> rows,
        decimal difference,
        DateOnly today)
    {
        Dictionary<StockLevel, decimal> changes = rows
            .Where(row => row.QuantityOnHand < 0)
            .ToDictionary(row => row, row => -row.QuantityOnHand);
        decimal left = difference - changes.Values.Sum();

        foreach (StockLevel row in rows.Where(row => row.QuantityOnHand > 0).InTakingOrder(today))
        {
            if (left >= 0)
                break;

            decimal share = Math.Min(-left, row.QuantityOnHand);
            changes[row] = -share;
            left += share;
        }

        if (left > 0)
        {
            StockLevel newest = rows
                .OrderByDescending(row => row.Batch?.CreatedAtUtc)
                .ThenByDescending(row => row.BatchId)
                .ThenByDescending(row => row.Id)
                .First();
            changes[newest] = changes.GetValueOrDefault(newest) + left;
        }

        return changes;
    }
}
