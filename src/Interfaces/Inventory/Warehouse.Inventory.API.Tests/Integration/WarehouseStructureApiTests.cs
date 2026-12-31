using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Enums;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;

namespace Warehouse.Inventory.API.Tests.Integration;

/// <summary>
/// Covers warehouses, zones, storage locations and warehouse transfers over HTTP.
/// </summary>
[TestFixture]
[Category("SDD-INV-003")]
public sealed class WarehouseStructureApiTests : InventoryApiTestBase
{
    private const string Warehouses = "/api/v1/warehouses";
    private const string Zones = "/api/v1/zones";
    private const string Locations = "/api/v1/storage-locations";
    private const string Transfers = "/api/v1/transfers";

    [Test]
    public async Task Warehouse_ChangeDeactivateReactivate_StateFollows()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("warehouses:all");
        JsonNode warehouse = await CreateAsync(client, Warehouses, new { code = "WH-SOFIA", name = "Sofia Warehouse" });
        string url = $"{Warehouses}/{warehouse["id"]}";
        object change = new { name = "Sofia Central Warehouse" };

        // Act
        HttpResponseMessage changed = await client.PutAsJsonAsync(url, change);
        JsonNode listed = await ReadJsonAsync(await client.GetAsync(Warehouses));
        HttpResponseMessage deactivated = await client.DeleteAsync(url);
        HttpResponseMessage changedWhileInactive = await client.PutAsJsonAsync(url, change);
        HttpResponseMessage reactivated = await client.PostAsync($"{url}/reactivate", null);
        HttpResponseMessage reactivatedAgain = await client.PostAsync($"{url}/reactivate", null);
        JsonNode active = await ReadJsonAsync(await client.GetAsync(url));

        // Assert
        await AssertProblemAsync(changedWhileInactive, HttpStatusCode.NotFound, "WAREHOUSE_NOT_FOUND");
        await AssertProblemAsync(reactivatedAgain, HttpStatusCode.BadRequest, "WAREHOUSE_ALREADY_ACTIVE");
        Assert.Multiple(() =>
        {
            Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((string?)listed["items"]![0]!["name"], Is.EqualTo("Sofia Central Warehouse"));
            Assert.That(deactivated.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(reactivated.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((bool?)active["isActive"], Is.True);
        });
    }

    [Test]
    public async Task Zone_RenameThenDelete_SearchFollowsAndZoneInUseIsProtected()
    {
        // Arrange
        StockLevel stock = await SeedStockAsync();
        HttpClient client = CreateAuthenticatedClient("zones:all");
        JsonNode zone = await CreateAsync(client, Zones, new { warehouseId = 201, code = "C", name = "Zone C" });
        string url = $"{Zones}/{zone["id"]}";

        // Act
        HttpResponseMessage changed = await client.PutAsJsonAsync(url, new { name = "Zone C - Picking" });
        JsonNode found = await ReadJsonAsync(await client.GetAsync($"{Zones}?warehouseId=201&code=C"));
        HttpResponseMessage deleted = await client.DeleteAsync(url);
        HttpResponseMessage usedZoneDeleted = await client.DeleteAsync($"{Zones}/{stock.Location!.ZoneId}");

        // Assert
        await AssertProblemAsync(usedZoneDeleted, HttpStatusCode.Conflict, "ZONE_HAS_LOCATIONS");
        await AssertProblemAsync(await client.GetAsync(url), HttpStatusCode.NotFound, "ZONE_NOT_FOUND");
        Assert.Multiple(() =>
        {
            Assert.That((string?)zone["warehouseName"], Is.EqualTo("Sofia Central Warehouse"));
            Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((int?)found["totalCount"], Is.EqualTo(1));
            Assert.That((string?)found["items"]![0]!["name"], Is.EqualTo("Zone C - Picking"));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }

    [Test]
    public async Task Location_ChangeThenDelete_SearchFollowsAndLocationWithStockIsProtected()
    {
        // Arrange
        StockLevel stock = await SeedStockAsync();
        int zoneId = stock.Location!.ZoneId!.Value;
        HttpClient client = CreateAuthenticatedClient("storage-locations:all");
        JsonNode location = await CreateAsync(client, Locations, new { zoneId, code = "B-BULK-01", name = "Bulk Area", locationType = "Shelf" });
        string url = $"{Locations}/{location["id"]}";

        // Act
        HttpResponseMessage changed = await client.PutAsJsonAsync(url, new { name = "Bulk Area 1", locationType = "Bulk", capacity = 100m });
        JsonNode found = await ReadJsonAsync(await client.GetAsync($"{Locations}?zoneId={zoneId}&code=B-BULK"));
        HttpResponseMessage deleted = await client.DeleteAsync(url);
        HttpResponseMessage usedLocationDeleted = await client.DeleteAsync($"{Locations}/{stock.LocationId}");

        // Assert
        await AssertProblemAsync(usedLocationDeleted, HttpStatusCode.Conflict, "LOCATION_HAS_STOCK");
        await AssertProblemAsync(await client.GetAsync(url), HttpStatusCode.NotFound, "LOCATION_NOT_FOUND");
        Assert.Multiple(() =>
        {
            Assert.That((int?)location["warehouseId"], Is.EqualTo(201));
            Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((int?)found["totalCount"], Is.EqualTo(1));
            Assert.That((string?)found["items"]![0]!["locationType"], Is.EqualTo("Bulk"));
            Assert.That((decimal?)found["items"]![0]!["capacity"], Is.EqualTo(100m));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }

    [Test]
    public async Task CompleteTransfer_Draft_MovesStockAndRecordsWhoAndWhen()
    {
        // Arrange
        await SeedStockAsync();
        HttpClient clerk = CreateAuthenticatedClient("warehouse-transfers:all");
        HttpClient manager = CreateAuthenticatedClient(out int managerId, "warehouse-transfers:update");
        JsonNode transfer = await CreateTransferAsync(clerk, quantity: 25m);

        // Act
        JsonNode completed = await ReadJsonAsync(await manager.PostAsJsonAsync($"{Transfers}/{transfer["id"]}/complete", new { }));

        // Assert
        List<StockLevel> levels = await QueryAsync(db => db.StockLevels.ToListAsync());
        List<StockMovement> movements = await QueryAsync(db => db.StockMovements.ToListAsync());
        Assert.Multiple(() =>
        {
            Assert.That((string?)completed["status"], Is.EqualTo("Completed"));
            Assert.That((int?)completed["completedByUserId"], Is.EqualTo(managerId));
            Assert.That((DateTime?)completed["completedAtUtc"], Is.EqualTo(DateTime.UtcNow).Within(1).Minutes);

            Assert.That(
                levels.Select(l => (l.ProductId, l.WarehouseId, l.LocationId, l.QuantityOnHand)),
                Is.EquivalentTo(new[] { (101, 201, (int?)301, 75m), (101, 202, (int?)302, 25m) }));

            Assert.That(
                movements.Select(m => (m.ProductId, m.WarehouseId, m.LocationId, m.Quantity)),
                Is.EquivalentTo(new[] { (101, 201, (int?)301, -25m), (101, 202, (int?)302, 25m) }));
            Assert.That(movements.Select(m => m.ReasonCode), Is.All.EqualTo(StockMovementReason.Transfer));
            Assert.That(movements.Select(m => m.ReferenceType), Is.All.EqualTo(StockMovementReferenceType.WarehouseTransfer));
            Assert.That(movements.Select(m => m.ReferenceId), Is.All.EqualTo((int)transfer["id"]!));
            Assert.That(movements.Select(m => m.CreatedByUserId), Is.All.EqualTo(managerId));
        });
    }

    [Test]
    public async Task CompleteTransfer_SeveralBatches_TakesFromAllAndKeepsTheBatch()
    {
        // Arrange
        await SeedStockAsync();
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        await SeedAsync(
            new Batch { Id = 601, ProductId = 101, BatchNumber = "PROD-001-202612-001", ExpiryDate = today.AddDays(10) },
            new Batch { Id = 602, ProductId = 101, BatchNumber = "PROD-001-202612-002", ExpiryDate = today.AddDays(20) },
            new StockLevel { ProductId = 101, WarehouseId = 201, LocationId = 301, BatchId = 601, QuantityOnHand = 2m },
            new StockLevel { ProductId = 101, WarehouseId = 201, LocationId = 301, BatchId = 602, QuantityOnHand = 3m });
        HttpClient clerk = CreateAuthenticatedClient("warehouse-transfers:all");
        JsonNode transfer = await CreateTransferAsync(clerk, quantity: 103m);
        await SeedAsync(new StockLevel { ProductId = 101, WarehouseId = 202, LocationId = 302, BatchId = 602, QuantityOnHand = 1m });

        // Act
        HttpResponseMessage completed = await clerk.PostAsJsonAsync($"{Transfers}/{transfer["id"]}/complete", new { });

        // Assert
        await ReadJsonAsync(completed);
        List<StockLevel> levels = await QueryAsync(db => db.StockLevels.ToListAsync());
        List<StockMovement> movements = await QueryAsync(db => db.StockMovements.ToListAsync());
        Assert.Multiple(() =>
        {
            Assert.That(
                levels.Select(l => (l.WarehouseId, l.BatchId, l.QuantityOnHand)),
                Is.EquivalentTo(new[] { (201, (int?)null, 2m), (201, 601, 0m), (201, 602, 0m), (202, 601, 2m), (202, 602, 4m), (202, null, 98m) }));
            Assert.That(
                movements.Select(m => (m.WarehouseId, m.BatchId, m.Quantity)),
                Is.EquivalentTo(new[] { (201, (int?)601, -2m), (202, 601, 2m), (201, 602, -3m), (202, 602, 3m), (201, null, -98m), (202, null, 98m) }));
        });
    }

    [Test]
    public async Task CompleteTransfer_MoreThanOnHand_Returns409AndMovesNothing()
    {
        // Arrange
        await SeedStockAsync();
        HttpClient client = CreateAuthenticatedClient("warehouse-transfers:all");
        JsonNode transfer = await CreateTransferAsync(client, quantity: 101m);
        string url = $"{Transfers}/{transfer["id"]}";

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync($"{url}/complete", new { });

        // Assert
        await AssertProblemAsync(response, HttpStatusCode.Conflict, "INSUFFICIENT_STOCK");
        JsonNode unchanged = await ReadJsonAsync(await client.GetAsync(url));
        decimal onHand = await QueryAsync(db => db.StockLevels.SumAsync(l => l.QuantityOnHand));
        int movements = await QueryAsync(db => db.StockMovements.CountAsync());
        Assert.Multiple(() =>
        {
            Assert.That((string?)unchanged["status"], Is.EqualTo("Draft"));
            Assert.That(onHand, Is.EqualTo(100m));
            Assert.That(movements, Is.Zero);
        });
    }

    [Test]
    public async Task CancelTransfer_Draft_CanNoLongerBeCompleted()
    {
        // Arrange
        await SeedStockAsync();
        HttpClient client = CreateAuthenticatedClient("warehouse-transfers:all");
        JsonNode transfer = await CreateTransferAsync(client, quantity: 25m);
        string url = $"{Transfers}/{transfer["id"]}";

        // Act
        JsonNode drafts = await ReadJsonAsync(await client.GetAsync($"{Transfers}?status=Draft&sourceWarehouseId=201"));
        HttpResponseMessage cancelled = await client.PostAsync($"{url}/cancel", null);
        HttpResponseMessage completed = await client.PostAsJsonAsync($"{url}/complete", new { });

        // Assert
        await AssertProblemAsync(completed, HttpStatusCode.Conflict, "TRANSFER_NOT_DRAFT");
        JsonNode closed = await ReadJsonAsync(await client.GetAsync(url));
        Assert.Multiple(() =>
        {
            Assert.That((int?)drafts["totalCount"], Is.EqualTo(1));
            Assert.That((string?)drafts["items"]![0]!["destinationWarehouseName"], Is.EqualTo("Plovdiv Regional Warehouse"));
            Assert.That(cancelled.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((string?)closed["status"], Is.EqualTo("Cancelled"));
        });
    }

    /// <summary>
    /// Creates a draft transfer of the seeded stock to an empty shelf in Plovdiv, next to an older cancelled one.
    /// </summary>
    private async Task<JsonNode> CreateTransferAsync(HttpClient client, decimal quantity)
    {
        await SeedAsync(
            new WarehouseEntity { Id = 202, Code = "WH-PLOVDIV", Name = "Plovdiv Regional Warehouse" },
            NewShelf(302, "A-R01-S01", warehouseId: 202),
            new WarehouseTransfer { Id = 501, SourceWarehouseId = 201, DestinationWarehouseId = 202, Status = "Cancelled" });

        return await CreateAsync(client, Transfers, new
        {
            sourceWarehouseId = 201,
            destinationWarehouseId = 202,
            lines = new[] { new { productId = 101, quantity, sourceLocationId = 301, destinationLocationId = 302 } }
        });
    }
}
