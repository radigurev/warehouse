using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Enums;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;

namespace Warehouse.Inventory.API.Tests.Integration;

/// <summary>
/// Covers stock levels, stock movements, batches and inventory adjustments over HTTP.
/// </summary>
[TestFixture]
[Category("SDD-INV-002")]
public sealed class StockApiTests : InventoryApiTestBase
{
    private const string StockLevels = "/api/v1/stock-levels";
    private const string Movements = "/api/v1/stock-movements";
    private const string Batches = "/api/v1/batches";
    private const string Adjustments = "/api/v1/adjustments";

    [Test]
    public async Task RecordMovement_ReceiptShipmentOversell_StockFollowsAndNeverGoesNegative()
    {
        // Arrange
        StockLevel stock = await SeedStockAsync();
        HttpClient client = CreateAuthenticatedClient(out int userId, "stock-movements:all");

        // Act
        HttpResponseMessage received = await RecordMovementAsync(client, 40m, StockMovementReason.Receipt);
        HttpResponseMessage shipped = await RecordMovementAsync(client, -30m, StockMovementReason.Shipment);
        HttpResponseMessage oversold = await RecordMovementAsync(client, -111m, StockMovementReason.Shipment);
        JsonNode shipments = await ReadJsonAsync(await client.GetAsync($"{Movements}?productId=101&warehouseId=201&reasonCode=Shipment"));

        // Assert
        await AssertProblemAsync(oversold, HttpStatusCode.Conflict, "INSUFFICIENT_STOCK");
        StockLevel level = await QueryAsync(db => db.StockLevels.SingleAsync());
        JsonNode shipment = shipments["items"]!.AsArray().Single()!;
        Assert.Multiple(() =>
        {
            Assert.That(received.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(shipped.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(level.Id, Is.EqualTo(stock.Id));
            Assert.That(level.QuantityOnHand, Is.EqualTo(110m));
            Assert.That((decimal?)shipment["quantity"], Is.EqualTo(-30m));
            Assert.That((string?)shipment["reasonCode"], Is.EqualTo("Shipment"));
            Assert.That((int?)shipment["createdByUserId"], Is.EqualTo(userId));
        });
    }

    [Test]
    public async Task RecordMovement_BatchTrackedProduct_NeedsBatchAndBooksOnIt()
    {
        // Arrange
        await SeedSolventAsync();
        HttpClient client = CreateAuthenticatedClient("stock-movements:create");
        StockMovementReason reasonCode = StockMovementReason.Receipt;

        // Act
        HttpResponseMessage withoutBatch = await client.PostAsJsonAsync(Movements, new { productId = 103, warehouseId = 201, quantity = 80m, reasonCode });
        HttpResponseMessage withBatch = await client.PostAsJsonAsync(Movements, new { productId = 103, warehouseId = 201, batchId = 402, quantity = 80m, reasonCode });

        // Assert
        await AssertProblemAsync(withoutBatch, HttpStatusCode.BadRequest, "BATCH_REQUIRED");
        await ReadJsonAsync(withBatch, HttpStatusCode.Created);
        StockLevel level = await QueryAsync(db => db.StockLevels.SingleAsync());
        StockMovement movement = await QueryAsync(db => db.StockMovements.SingleAsync());
        Assert.Multiple(() =>
        {
            Assert.That(level.QuantityOnHand, Is.EqualTo(120m));
            Assert.That(movement.BatchId, Is.EqualTo(402));
            Assert.That(movement.Quantity, Is.EqualTo(80m));
        });
    }

    [Test]
    public async Task RecordMovement_ReasonCodeByName_BooksTheMovement()
    {
        // Arrange
        await SeedStockAsync();
        HttpClient client = CreateAuthenticatedClient("stock-movements:create");
        object request = new { productId = 101, warehouseId = 201, locationId = 301, quantity = -5m, reasonCode = "WriteOff" };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(Movements, request);

        // Assert
        JsonNode movement = await ReadJsonAsync(response, HttpStatusCode.Created);
        Assert.That((string?)movement["reasonCode"], Is.EqualTo("WriteOff"));
    }

    [Test]
    public async Task RecordMovement_LooksLikeProductionConsumption_StillNeedsStock()
    {
        // Arrange
        await SeedStockAsync();
        HttpClient client = CreateAuthenticatedClient("stock-movements:create");
        object request = new
        {
            productId = 101,
            warehouseId = 201,
            locationId = 301,
            quantity = -101m,
            reasonCode = "ProductionConsumption",
            sourceEventId = "MaterialConsumption:501"
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(Movements, request);

        // Assert
        await AssertProblemAsync(response, HttpStatusCode.Conflict, "INSUFFICIENT_STOCK");
    }

    [Test]
    public async Task StockLevels_SeveralLocations_ReadEndpointsAgree()
    {
        // Arrange
        StockLevel stock = await SeedStockAsync();
        StockLevel partlyReserved = new()
        {
            ProductId = 101,
            WarehouseId = 201,
            Location = NewShelf(302, "C-BIN-001", warehouseId: 201),
            QuantityOnHand = 30m,
            QuantityReserved = 5m
        };
        StockLevel otherWarehouse = new()
        {
            ProductId = 101,
            Warehouse = new WarehouseEntity { Id = 202, Code = "WH-PLOVDIV", Name = "Plovdiv Regional Warehouse" },
            Location = NewShelf(303, "A-R01-S01", warehouseId: 202),
            QuantityOnHand = 75m
        };
        await SeedAsync(partlyReserved, otherWarehouse);
        HttpClient client = CreateAuthenticatedClient("stock-levels:read");

        // Act
        JsonNode one = await ReadJsonAsync(await client.GetAsync($"{StockLevels}/{partlyReserved.Id}"));
        JsonNode found = await ReadJsonAsync(await client.GetAsync($"{StockLevels}?productId=101&warehouseId=201&minQuantity=50"));
        JsonNode summary = await ReadJsonAsync(await client.GetAsync($"{StockLevels}/summary/101"));
        JsonNode available = await ReadJsonAsync(await client.GetAsync($"{StockLevels}/availability?warehouseId=201&productId=101"));
        JsonNode neverStocked = await ReadJsonAsync(await client.GetAsync($"{StockLevels}/availability?warehouseId=202&productId=999"));

        // Assert
        await AssertProblemAsync(await client.GetAsync($"{StockLevels}/999"), HttpStatusCode.NotFound, "STOCK_LEVEL_NOT_FOUND");
        await AssertProblemAsync(await client.GetAsync($"{StockLevels}/summary/999"), HttpStatusCode.NotFound, "PRODUCT_NOT_FOUND");
        Assert.Multiple(() =>
        {
            Assert.That((decimal?)one["quantityOnHand"], Is.EqualTo(30m));
            Assert.That((decimal?)one["reservedQuantity"], Is.EqualTo(5m));
            Assert.That((decimal?)one["availableQuantity"], Is.EqualTo(25m));
            Assert.That(found["items"]!.AsArray().Select(level => (int?)level!["id"]), Is.EqualTo(new[] { stock.Id }));
            Assert.That((decimal?)summary["totalOnHand"], Is.EqualTo(205m));
            Assert.That((decimal?)summary["totalReserved"], Is.EqualTo(5m));
            Assert.That((decimal?)summary["totalAvailable"], Is.EqualTo(200m));
            Assert.That((decimal?)available["totalAvailableQuantity"], Is.EqualTo(125m));
            Assert.That((decimal?)neverStocked["totalAvailableQuantity"], Is.Zero);
        });
    }

    [Test]
    public async Task Batch_ChangeThenDeactivate_ReadAndSearchFollow()
    {
        // Arrange
        await SeedSolventAsync();
        HttpClient client = CreateAuthenticatedClient("batches:all");
        DateOnly expiry = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);
        object request = new { productId = 103, batchNumber = "SOL-2026-003", expiryDate = expiry };
        JsonNode batch = await CreateAsync(client, Batches, request);
        string url = $"{Batches}/{batch["id"]}";

        // Act
        HttpResponseMessage duplicate = await client.PostAsJsonAsync(Batches, request);
        HttpResponseMessage changed = await client.PutAsJsonAsync(url, new { expiryDate = expiry.AddMonths(6), notes = "Shelf life extended" });
        JsonNode found = await ReadJsonAsync(await client.GetAsync($"{Batches}?productId=103&batchNumber=SOL"));
        HttpResponseMessage deactivated = await client.DeleteAsync(url);
        JsonNode inactive = await ReadJsonAsync(await client.GetAsync(url));

        // Assert
        await AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "DUPLICATE_BATCH_NUMBER");
        Assert.Multiple(() =>
        {
            Assert.That((string?)batch["productName"], Is.EqualTo("Industrial Solvent A"));
            Assert.That((bool?)batch["isActive"], Is.True);
            Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(
                found["items"]!.AsArray().Select(item => ((string?)item!["batchNumber"], (decimal?)item["quantityOnHand"])),
                Is.EquivalentTo(new[] { ("SOL-2026-002", 40m), ("SOL-2026-003", 0m) }));
            Assert.That(deactivated.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((bool?)inactive["isActive"], Is.False);
            Assert.That((string?)inactive["expiryDate"], Is.EqualTo(expiry.AddMonths(6).ToString("yyyy-MM-dd")));
            Assert.That((string?)inactive["notes"], Is.EqualTo("Shelf life extended"));
        });
    }

    [Test]
    public async Task ApplyAdjustment_Approved_ChangesStockAndRecordsWhoAndWhen()
    {
        // Arrange
        await SeedStockAsync();
        HttpClient clerk = CreateAuthenticatedClient("inventory-adjustments:create", "inventory-adjustments:read");
        HttpClient manager = CreateAuthenticatedClient(out int managerId, "inventory-adjustments:approve");
        HttpClient keeper = CreateAuthenticatedClient(out int keeperId, "inventory-adjustments:apply");
        JsonNode adjustment = await CreateAdjustmentAsync(clerk);
        string url = $"{Adjustments}/{adjustment["id"]}";

        // Act
        HttpResponseMessage appliedTooEarly = await keeper.PostAsync($"{url}/apply", null);
        HttpResponseMessage approved = await manager.PostAsJsonAsync($"{url}/approve", new { });
        HttpResponseMessage rejectedTooLate = await manager.PostAsJsonAsync($"{url}/reject", new { notes = "Recount first" });
        JsonNode applied = await ReadJsonAsync(await keeper.PostAsync($"{url}/apply", null));

        // Assert
        await AssertProblemAsync(appliedTooEarly, HttpStatusCode.Conflict, "ADJUSTMENT_NOT_APPROVED");
        await AssertProblemAsync(rejectedTooLate, HttpStatusCode.Conflict, "ADJUSTMENT_NOT_PENDING");
        StockLevel level = await QueryAsync(db => db.StockLevels.SingleAsync());
        StockMovement movement = await QueryAsync(db => db.StockMovements.SingleAsync());
        Assert.Multiple(() =>
        {
            Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((string?)applied["status"], Is.EqualTo("Applied"));
            Assert.That((int?)applied["approvedByUserId"], Is.EqualTo(managerId));
            Assert.That((DateTime?)applied["approvedAtUtc"], Is.EqualTo(DateTime.UtcNow).Within(1).Minutes);
            Assert.That((int?)applied["appliedByUserId"], Is.EqualTo(keeperId));
            Assert.That((DateTime?)applied["appliedAtUtc"], Is.EqualTo(DateTime.UtcNow).Within(1).Minutes);

            Assert.That(level.QuantityOnHand, Is.EqualTo(95m));
            Assert.That((movement.ProductId, movement.WarehouseId, movement.LocationId, movement.Quantity), Is.EqualTo((101, 201, (int?)301, -5m)));
            Assert.That(movement.ReasonCode, Is.EqualTo(StockMovementReason.Adjustment));
            Assert.That(movement.ReferenceType, Is.EqualTo(StockMovementReferenceType.InventoryAdjustment));
            Assert.That(movement.ReferenceId, Is.EqualTo((int)adjustment["id"]!));
            Assert.That(movement.CreatedByUserId, Is.EqualTo(keeperId));
        });
    }

    [Test]
    public async Task RejectAdjustment_Pending_RecordsReasonAndKeepsStock()
    {
        // Arrange
        await SeedStockAsync();
        HttpClient client = CreateAuthenticatedClient(out int userId, "inventory-adjustments:all");
        JsonNode adjustment = await CreateAdjustmentAsync(client);

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync($"{Adjustments}/{adjustment["id"]}/reject", new { notes = "Units were moved to Zone B" });
        JsonNode rejected = await ReadJsonAsync(await client.GetAsync($"{Adjustments}/{adjustment["id"]}"));
        JsonNode found = await ReadJsonAsync(await client.GetAsync($"{Adjustments}?status=Rejected"));
        JsonNode pending = await ReadJsonAsync(await client.GetAsync($"{Adjustments}?status=Pending"));

        // Assert
        StockLevel level = await QueryAsync(db => db.StockLevels.SingleAsync());
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((string?)rejected["status"], Is.EqualTo("Rejected"));
            Assert.That((string?)rejected["rejectionReason"], Is.EqualTo("Units were moved to Zone B"));
            Assert.That((int?)rejected["rejectedByUserId"], Is.EqualTo(userId));
            Assert.That((DateTime?)rejected["rejectedAtUtc"], Is.EqualTo(DateTime.UtcNow).Within(1).Minutes);
            Assert.That((int?)found["totalCount"], Is.EqualTo(1));
            Assert.That((int?)pending["totalCount"], Is.Zero);
            Assert.That(level.QuantityOnHand, Is.EqualTo(100m));
        });
    }

    [Test]
    [Category("SDD-INV-004")]
    public async Task ApplyAdjustment_FromStocktake_BooksCountAdjustmentForTheSession()
    {
        // Arrange
        await SeedStockAsync();
        InventoryAdjustment adjustment = new()
        {
            Reason = "Stocktake variance",
            Status = "Approved",
            SourceStocktakeSession = new StocktakeSession { Id = 601, WarehouseId = 201, Name = "Q1 Sofia Full Count", Status = "Completed" },
            Lines = [new InventoryAdjustmentLine { ProductId = 101, WarehouseId = 201, LocationId = 301, ExpectedQuantity = 100m, ActualQuantity = 97m }]
        };
        await SeedAsync(adjustment);
        HttpClient client = CreateAuthenticatedClient("inventory-adjustments:apply");

        // Act
        HttpResponseMessage response = await client.PostAsync($"{Adjustments}/{adjustment.Id}/apply", null);

        // Assert
        await ReadJsonAsync(response);
        StockMovement movement = await QueryAsync(db => db.StockMovements.SingleAsync());
        Assert.Multiple(() =>
        {
            Assert.That(movement.Quantity, Is.EqualTo(-3m));
            Assert.That(movement.ReasonCode, Is.EqualTo(StockMovementReason.CountAdjustment));
            Assert.That(movement.ReferenceType, Is.EqualTo(StockMovementReferenceType.StocktakeSession));
            Assert.That(movement.ReferenceId, Is.EqualTo(601));
        });
    }

    /// <summary>
    /// Posts a movement of the seeded stock.
    /// </summary>
    private static Task<HttpResponseMessage> RecordMovementAsync(HttpClient client, decimal quantity, StockMovementReason reasonCode) =>
        client.PostAsJsonAsync(Movements, new { productId = 101, warehouseId = 201, locationId = 301, quantity, reasonCode });

    /// <summary>
    /// Creates an adjustment with one line that matches the stock and one that corrects it from 100 to 95.
    /// </summary>
    private async Task<JsonNode> CreateAdjustmentAsync(HttpClient client)
    {
        await SeedAsync(NewProduct(126, "PROD-026", "Steel Sheet 3mm"));

        return await CreateAsync(client, Adjustments, new
        {
            warehouseId = 201,
            reason = "Cycle count discrepancy",
            lines = new[]
            {
                new { productId = 126, locationId = 301, actualQuantity = 0m },
                new { productId = 101, locationId = 301, actualQuantity = 95m }
            }
        });
    }

    /// <summary>
    /// Seeds 40 units of a batch-tracked product on batch 402.
    /// </summary>
    private Task SeedSolventAsync()
    {
        Product solvent = NewProduct(103, "PROD-003", "Industrial Solvent A");
        solvent.RequiresBatchTracking = true;

        return SeedAsync(new StockLevel
        {
            Product = solvent,
            Warehouse = new WarehouseEntity { Id = 201, Code = "WH-SOFIA", Name = "Sofia Central Warehouse" },
            Batch = new Batch { Id = 402, Product = solvent, BatchNumber = "SOL-2026-002" },
            QuantityOnHand = 40m
        });
    }
}
