using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Enums;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;

namespace Warehouse.Inventory.API.Tests.Integration;

/// <summary>
/// Covers stocktake sessions and their counts over HTTP.
/// </summary>
[TestFixture]
[Category("SDD-INV-004")]
public sealed class StocktakeApiTests : InventoryApiTestBase
{
    private const string Sessions = "/api/v1/stocktake";

    [Test]
    public async Task Session_ZoneCountedWithVariance_CreatesPendingAdjustment()
    {
        // Arrange
        StockLevel stock = await SeedStockAsync();
        await SeedAsync(new StockLevel { ProductId = 101, WarehouseId = 201, Location = NewShelf(302, "C-BIN-001", warehouseId: 201), QuantityOnHand = 30m });
        HttpClient counter = CreateAuthenticatedClient("stocktake:all");
        HttpClient manager = CreateAuthenticatedClient(out int managerId, "stocktake:all");
        JsonNode session = await CreateAsync(counter, Sessions, new { warehouseId = 201, zoneId = stock.Location!.ZoneId, name = "April Sofia Zone B Count" });
        string url = $"{Sessions}/{session["id"]}";

        // Act
        JsonNode started = await ReadJsonAsync(await counter.PostAsync($"{url}/start", null));
        JsonNode snapshot = started["counts"]!.AsArray().Single()!;
        HttpResponseMessage counted = await counter.PutAsJsonAsync($"{url}/counts/{snapshot["id"]}", new { countedQuantity = 95m });
        JsonNode completed = await ReadJsonAsync(await manager.PostAsync($"{url}/complete", null));
        JsonNode variances = await ReadJsonAsync(await counter.GetAsync($"{url}/variance-report"));
        JsonNode adjustment = await ReadJsonAsync(await counter.PostAsync($"{url}/create-adjustment", null), HttpStatusCode.Created);

        // Assert
        StocktakeSession stored = await QueryAsync(db => db.StocktakeSessions.SingleAsync());
        JsonNode line = adjustment["lines"]!.AsArray().Single()!;
        Assert.Multiple(() =>
        {
            Assert.That((string?)session["status"], Is.EqualTo("Draft"));

            Assert.That((string?)started["status"], Is.EqualTo("InProgress"));
            Assert.That((DateTime?)started["startedAtUtc"], Is.EqualTo(DateTime.UtcNow).Within(1).Minutes);
            Assert.That((int?)snapshot["productId"], Is.EqualTo(101));
            Assert.That((int?)snapshot["locationId"], Is.EqualTo(301));
            Assert.That((decimal?)snapshot["expectedQuantity"], Is.EqualTo(100m));
            Assert.That(counted.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            Assert.That((string?)completed["status"], Is.EqualTo("Completed"));
            Assert.That((DateTime?)completed["completedAtUtc"], Is.EqualTo(DateTime.UtcNow).Within(1).Minutes);
            Assert.That(stored.CompletedByUserId, Is.EqualTo(managerId));
            Assert.That((decimal?)variances[0]!["variance"], Is.EqualTo(-5m));

            Assert.That((string?)adjustment["status"], Is.EqualTo("Pending"));
            Assert.That((int?)adjustment["sourceStocktakeSessionId"], Is.EqualTo(stored.Id));
            Assert.That((int?)line["locationId"], Is.EqualTo(301));
            Assert.That((decimal?)line["expectedQuantity"], Is.EqualTo(100m));
            Assert.That((decimal?)line["actualQuantity"], Is.EqualTo(95m));
        });
    }

    [Test]
    public async Task Session_SeveralBatchesPerPlace_OneLineEachAndShortageBooked()
    {
        // Arrange
        Product product = NewProduct(101, "PROD-001", "Steel Sheet 2mm");
        await SeedAsync(
            new WarehouseEntity { Id = 201, Code = "WH-SOFIA", Name = "Sofia Central Warehouse" },
            NewShelf(301, "B-R01-S01", warehouseId: 201),
            NewBatchRow(1, product, locationId: 301, onHand: 0m, reserved: 5m),
            NewBatchRow(2, product, locationId: 301, onHand: 28m),
            NewBatchRow(3, product, locationId: null, onHand: 4m),
            NewBatchRow(4, product, locationId: null, onHand: 0m));
        HttpClient client = CreateAuthenticatedClient("stocktake:all", "inventory-adjustments:all");
        JsonNode session = await CreateAsync(client, Sessions, new { warehouseId = 201, name = "Q1 Sofia Full Count" });
        string url = $"{Sessions}/{session["id"]}";

        // Act
        JsonNode started = await ReadJsonAsync(await client.PostAsync($"{url}/start", null));
        List<(int? LocationId, decimal? Expected)> lines = started["counts"]!.AsArray()
            .Select(count => ((int?)count!["locationId"], (decimal?)count["expectedQuantity"]))
            .ToList();
        Assert.That(lines, Is.EquivalentTo(new[] { ((int?)301, (decimal?)28m), (null, 4m) }));

        JsonNode shelfLine = started["counts"]!.AsArray().Single(count => (int?)count!["locationId"] == 301)!;
        JsonNode otherLine = started["counts"]!.AsArray().Single(count => count!["locationId"] is null)!;
        HttpResponseMessage removed = await client.DeleteAsync($"{url}/counts/{shelfLine["id"]}");
        JsonNode added = await ReadJsonAsync(
            await client.PostAsJsonAsync($"{url}/counts", new { productId = 101, locationId = 301, countedQuantity = 25m }),
            HttpStatusCode.Created);
        await ReadJsonAsync(await client.PutAsJsonAsync($"{url}/counts/{otherLine["id"]}", new { countedQuantity = 4m }));
        await ReadJsonAsync(await client.PostAsync($"{url}/complete", null));
        JsonNode adjustment = await ReadJsonAsync(await client.PostAsync($"{url}/create-adjustment", null), HttpStatusCode.Created);
        string adjustmentUrl = $"/api/v1/adjustments/{adjustment["id"]}";
        await ReadJsonAsync(await client.PostAsJsonAsync($"{adjustmentUrl}/approve", new { }));
        await ReadJsonAsync(await client.PostAsync($"{adjustmentUrl}/apply", null));

        // Assert
        List<StockLevel> rows = await QueryAsync(db => db.StockLevels.OrderBy(s => s.Id).ToListAsync());
        StockMovement movement = await QueryAsync(db => db.StockMovements.SingleAsync());
        Assert.Multiple(() =>
        {
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((decimal?)added["expectedQuantity"], Is.EqualTo(28m));
            Assert.That(rows.Select(r => r.QuantityOnHand), Is.EqualTo(new[] { 0m, 25m, 4m, 0m }));
            Assert.That(rows.Select(r => r.QuantityReserved), Is.EqualTo(new[] { 5m, 0m, 0m, 0m }));
            Assert.That(
                (movement.Quantity, movement.BatchId, movement.ReasonCode),
                Is.EqualTo((-3m, rows[1].BatchId, StockMovementReason.CountAdjustment)));
        });
    }

    [Test]
    public async Task Counts_WrongEntryRemovedAndStockMatches_NothingToAdjust()
    {
        // Arrange
        await SeedStockAsync();
        await SeedAsync(NewProduct(126, "PROD-026", "Steel Sheet 3mm"));
        HttpClient client = CreateAuthenticatedClient("stocktake:all");
        string url = await StartSessionAsync(client);
        object wrongEntry = new { productId = 126, locationId = 301, countedQuantity = 3m };

        // Act
        JsonNode counts = await CreateAsync(client, $"{url}/counts", wrongEntry);
        HttpResponseMessage duplicate = await client.PostAsJsonAsync($"{url}/counts", wrongEntry);
        HttpResponseMessage removed = await client.DeleteAsync($"{url}/counts/{counts[1]!["id"]}");
        HttpResponseMessage removedAgain = await client.DeleteAsync($"{url}/counts/{counts[1]!["id"]}");
        HttpResponseMessage matched = await client.PutAsJsonAsync($"{url}/counts/{counts[0]!["id"]}", new { countedQuantity = 100m });
        HttpResponseMessage completed = await client.PostAsync($"{url}/complete", null);
        HttpResponseMessage adjusted = await client.PostAsync($"{url}/create-adjustment", null);

        // Assert
        await AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "DUPLICATE_COUNT_ENTRY");
        await AssertProblemAsync(removedAgain, HttpStatusCode.NotFound, "COUNT_ENTRY_NOT_FOUND");
        await AssertProblemAsync(adjusted, HttpStatusCode.BadRequest, "NO_VARIANCE");
        Assert.Multiple(() =>
        {
            Assert.That((string?)counts[1]!["productName"], Is.EqualTo("Steel Sheet 3mm"));
            Assert.That((decimal?)counts[1]!["expectedQuantity"], Is.Zero);
            Assert.That((decimal?)counts[1]!["variance"], Is.EqualTo(3m));
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(matched.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(completed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [Test]
    public async Task CancelSession_InProgress_CanNoLongerBeCompleted()
    {
        // Arrange
        await SeedStockAsync();
        HttpClient client = CreateAuthenticatedClient("stocktake:all");
        string url = await StartSessionAsync(client);

        // Act
        HttpResponseMessage reportedTooEarly = await client.GetAsync($"{url}/variance-report");
        HttpResponseMessage cancelled = await client.PostAsync($"{url}/cancel", null);
        HttpResponseMessage completed = await client.PostAsync($"{url}/complete", null);
        JsonNode found = await ReadJsonAsync(await client.GetAsync($"{Sessions}?warehouseId=201&status=Cancelled"));
        JsonNode inProgress = await ReadJsonAsync(await client.GetAsync($"{Sessions}?status=InProgress"));

        // Assert
        await AssertProblemAsync(reportedTooEarly, HttpStatusCode.Conflict, "SESSION_NOT_COMPLETED");
        await AssertProblemAsync(completed, HttpStatusCode.Conflict, "SESSION_NOT_IN_PROGRESS");
        Assert.Multiple(() =>
        {
            Assert.That(cancelled.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((int?)found["totalCount"], Is.EqualTo(1));
            Assert.That((int?)inProgress["totalCount"], Is.Zero);
        });
    }

    /// <summary>
    /// Builds a stock row in the Sofia warehouse on a new batch.
    /// </summary>
    private static StockLevel NewBatchRow(int id, Product product, int? locationId, decimal onHand, decimal reserved = 0m) => new()
    {
        Id = id,
        Product = product,
        WarehouseId = 201,
        LocationId = locationId,
        Batch = new Batch { Product = product, BatchNumber = $"{product.Code}-202612-{id:D3}" },
        QuantityOnHand = onHand,
        QuantityReserved = reserved
    };

    /// <summary>
    /// Starts a count of the whole Sofia warehouse and returns the URL of the session.
    /// </summary>
    private static async Task<string> StartSessionAsync(HttpClient client)
    {
        JsonNode session = await CreateAsync(client, Sessions, new { warehouseId = 201, name = "Q1 Sofia Full Count" });
        string url = $"{Sessions}/{session["id"]}";
        await ReadJsonAsync(await client.PostAsync($"{url}/start", null));
        return url;
    }
}
