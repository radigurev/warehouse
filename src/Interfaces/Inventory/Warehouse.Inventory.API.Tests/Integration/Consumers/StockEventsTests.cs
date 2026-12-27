using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Enums;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Inventory.API.Tests.Integration.Consumers;

/// <summary>
/// Covers how shipments, returns and reservations published by Fulfillment and Purchasing change stock.
/// </summary>
[TestFixture]
[Category("SDD-INV-002")]
public sealed class StockEventsTests : InventoryApiTestBase
{
    private const int WarehouseId = 201;
    private static readonly DateTime OccurredAt = new(2026, 12, 27, 9, 15, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    [Test]
    public async Task ShipmentDispatched_SeveralStockRows_TakesThemInOrderAndBooksOnce()
    {
        // Arrange
        await SeedProductsAsync(NewProduct(101, "PROD-001", "Steel Sheet 2mm"));
        await SeedAsync(
            NewStock(1, 101, 10m, reserved: 10m),
            NewStock(2, 101, 5m, expires: Today.AddDays(-1)),
            NewStock(3, 101, 3m, expires: Today.AddDays(30)),
            NewStock(4, 101, 2m, expires: Today),
            NewStock(5, 101, -0.8m));
        ShipmentDispatchedEvent shipment = NewShipment((101, 6m));

        // Act
        await DeliverAsync(shipment);
        await DeliverAsync(shipment);

        // Assert
        List<StockLevel> rows = await ReadStockAsync(101);
        List<StockMovement> movements = await QueryAsync(db => db.StockMovements.OrderBy(m => m.Id).ToListAsync());
        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(r => r.QuantityOnHand), Is.EqualTo(new[] { 9m, 5m, 0m, 0m, -0.8m }));
            Assert.That(rows.Select(r => r.QuantityReserved), Is.EqualTo(new[] { 10m, 0m, 0m, 0m, 0m }));
            Assert.That(
                movements.Select(m => (m.SourceEventId, m.Quantity, m.BatchId)),
                Is.EqualTo(new[] { ("Shipment:31:1", -2m, rows[3].BatchId), ("Shipment:31:2", -3m, rows[2].BatchId), ("Shipment:31:3", -1m, (int?)null) }));
            Assert.That(
                movements.Select(m => (m.ReasonCode, m.ReferenceType, m.ReferenceId, m.ReferenceNumber, m.CreatedByUserId, m.CreatedAtUtc)).Distinct(),
                Is.EqualTo(new[] { (StockMovementReason.Shipment, (StockMovementReferenceType?)StockMovementReferenceType.SalesOrder, (int?)41, "SO-20261227-0001", 7, OccurredAt) }));
            Assert.That(MessageBus.Published.Select<InventoryEventOccurredEvent>().Count(), Is.EqualTo(3));
        });
    }

    [Test]
    public async Task ShipmentDispatched_NotEnoughStock_GoesBelowZero()
    {
        // Arrange
        await SeedProductsAsync(NewProduct(101, "PROD-001", "Steel Sheet 2mm"), NewProduct(104, "PROD-004", "Epoxy Resin 2K"));
        await SeedAsync(NewStock(1, 101, 2m), NewStock(2, 101, 1m, expires: Today.AddDays(-1)));

        // Act
        await DeliverAsync(NewShipment((101, 5m), (104, 4m)));

        // Assert
        List<StockLevel> rows = await ReadStockAsync(101);
        StockLevel added = (await ReadStockAsync(104)).Single();
        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(r => r.QuantityOnHand), Is.EqualTo(new[] { 0m, -2m }));
            Assert.That((added.QuantityOnHand, added.LocationId, added.BatchId), Is.EqualTo((-4m, (int?)null, (int?)null)));
        });
    }

    [Test]
    public async Task StockReservation_PartlyPickedListCancelled_ShipmentReleasesAll()
    {
        // Arrange
        await SeedProductsAsync(NewProduct(101, "PROD-001", "Steel Sheet 2mm"), NewProduct(102, "PROD-002", "Aluminium Rod 10mm"));
        await SeedAsync(NewStock(1, 101, 10m, reserved: 9m), NewStock(2, 101, 10m), NewStock(3, 102, 10m));
        StockReservationRequestedEvent firstList = NewReservation((501, 101, 4m), (502, 102, 3m));

        // Act
        await DeliverAsync(firstList);
        await DeliverAsync(firstList);
        decimal[] afterFirstList = await ReadReservedAsync();
        await DeliverAsync(NewRelease((502, 102, 3m)));
        decimal[] afterCancel = await ReadReservedAsync();
        await DeliverAsync(NewReservation((503, 101, 4m), (504, 102, 3m)));
        decimal[] afterSecondList = await ReadReservedAsync();
        await DeliverAsync(NewShipment((101, 4m), (102, 3m)));
        decimal[] afterShipment = await ReadReservedAsync();

        // Assert
        List<StockLevel> steel = await ReadStockAsync(101);
        List<StockLevel> aluminium = await ReadStockAsync(102);
        Assert.Multiple(() =>
        {
            Assert.That(afterFirstList, Is.EqualTo(new[] { 10m, 3m, 3m }));
            Assert.That(afterCancel, Is.EqualTo(new[] { 10m, 3m, 0m }));
            Assert.That(afterSecondList, Is.EqualTo(new[] { 10m, 7m, 3m }));
            Assert.That(afterShipment, Is.EqualTo(new[] { 9m, 0m, 0m }));
            Assert.That(steel.Select(r => r.QuantityOnHand), Is.EqualTo(new[] { 6m, 10m }));
            Assert.That(aluminium.Select(r => r.QuantityOnHand), Is.EqualTo(new[] { 7m }));
        });
    }

    [Test]
    public async Task StockReservationReleased_ShortPick_ReleasesOnce()
    {
        // Arrange
        await SeedProductsAsync(NewProduct(101, "PROD-001", "Steel Sheet 2mm"));
        await SeedAsync(NewStock(1, 101, 0.75m, expires: Today.AddDays(5)), NewStock(2, 101, 150m, reserved: 10m));
        StockReservationReleasedEvent shortPick = NewRelease((501, 101, 1.45m));

        // Act
        await DeliverAsync(NewReservation((501, 101, 2.5m)));
        decimal[] afterReservation = await ReadReservedAsync();
        await DeliverAsync(shortPick);
        decimal[] afterRelease = await ReadReservedAsync();
        await DeliverAsync(shortPick);
        await DeliverAsync(NewRelease((502, 101, 1m)));
        decimal[] afterRepeat = await ReadReservedAsync();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(afterReservation, Is.EqualTo(new[] { 0.75m, 11.75m }));
            Assert.That(afterRelease, Is.EqualTo(new[] { 0.75m, 10.30m }));
            Assert.That(afterRepeat, Is.EqualTo(afterRelease));
        });
    }

    [Test]
    public async Task StockReservationRequested_OrderAlreadyShipped_ReservesNothing()
    {
        // Arrange
        await SeedProductsAsync(NewProduct(101, "PROD-001", "Steel Sheet 2mm"));
        await SeedAsync(NewStock(1, 101, 10m, reserved: 1m));

        // Act
        await DeliverAsync(NewShipment((101, 4m)));
        await DeliverAsync(NewReservation((501, 101, 4m)));

        // Assert
        Assert.That(await ReadReservedAsync(), Is.EqualTo(new[] { 1m }));
    }

    [Test]
    public async Task CustomerReturnReceived_BatchTrackedProduct_GoesToNewBatch()
    {
        // Arrange
        Product tracked = NewProduct(105, "PROD-005", "Circuit Board PCB-X1");
        tracked.RequiresBatchTracking = true;
        await SeedProductsAsync(tracked, NewProduct(106, "PROD-006", "Power Supply Unit 24V"));
        CustomerReturnReceivedEvent customerReturn = new()
        {
            CustomerReturnId = 51,
            CustomerReturnNumber = "RMA-20261227-0001",
            CustomerId = 61,
            SalesOrderId = 41,
            ReceivedByUserId = 7,
            ReceivedAtUtc = OccurredAt,
            Lines =
            [
                new CustomerReturnReceivedLine { CustomerReturnLineId = 1, ProductId = 105, WarehouseId = WarehouseId, Quantity = 3m },
                new CustomerReturnReceivedLine { CustomerReturnLineId = 2, ProductId = 106, WarehouseId = WarehouseId, Quantity = 4m },
                new CustomerReturnReceivedLine { CustomerReturnLineId = 3, ProductId = 106, WarehouseId = WarehouseId, Quantity = 1m }
            ]
        };

        // Act
        await DeliverAsync(customerReturn);
        await DeliverAsync(customerReturn);

        // Assert
        Batch batch = await QueryAsync(db => db.Batches.SingleAsync());
        List<StockLevel> rows = await QueryAsync(db => db.StockLevels.OrderBy(s => s.ProductId).ToListAsync());
        List<StockMovement> movements = await QueryAsync(db => db.StockMovements.OrderBy(m => m.Id).ToListAsync());
        Assert.Multiple(() =>
        {
            Assert.That((batch.ProductId, batch.BatchNumber, batch.ExpiryDate, batch.CreatedByUserId), Is.EqualTo((105, "PROD-005-202612-001", (DateOnly?)null, 7)));
            Assert.That(
                rows.Select(r => (r.ProductId, r.LocationId, r.BatchId, r.QuantityOnHand)),
                Is.EqualTo(new[] { (105, (int?)null, (int?)batch.Id, 3m), (106, (int?)null, (int?)null, 5m) }));
            Assert.That(
                movements.Select(m => (m.SourceEventId, m.BatchId, m.Quantity)),
                Is.EqualTo(new[] { ("CustomerReturn:51:1", (int?)batch.Id, 3m), ("CustomerReturn:51:2", (int?)null, 4m), ("CustomerReturn:51:3", (int?)null, 1m) }));
            Assert.That(
                movements.Select(m => (m.ReasonCode, m.ReferenceType, m.ReferenceId, m.ReferenceNumber)).Distinct(),
                Is.EqualTo(new[] { (StockMovementReason.CustomerReturn, (StockMovementReferenceType?)StockMovementReferenceType.SalesOrder, (int?)41, "RMA-20261227-0001") }));
        });
    }

    [Test]
    public async Task SupplierReturnCompleted_LineWithLocation_TakesOnlyFromThere()
    {
        // Arrange
        await SeedProductsAsync(NewProduct(101, "PROD-001", "Steel Sheet 2mm"));
        StockLevel onShelf = NewStock(1, 101, 1m);
        onShelf.Location = NewShelf(301, "B-R01-S01", WarehouseId);
        await SeedAsync(onShelf, NewStock(2, 101, 100m));
        SupplierReturnCompletedEvent supplierReturn = new()
        {
            SupplierReturnId = 71,
            SupplierReturnNumber = "SR-20261227-0001",
            SupplierId = 81,
            ConfirmedByUserId = 7,
            ConfirmedAtUtc = OccurredAt,
            Lines =
            [
                new SupplierReturnCompletedLine { SupplierReturnLineId = 1, ProductId = 101, WarehouseId = WarehouseId, LocationId = 301, Quantity = 1.5m },
                new SupplierReturnCompletedLine { SupplierReturnLineId = 2, ProductId = 101, WarehouseId = WarehouseId, Quantity = 2m }
            ]
        };

        // Act
        await DeliverAsync(supplierReturn);

        // Assert
        List<StockLevel> rows = await ReadStockAsync(101);
        List<StockMovement> movements = await QueryAsync(db => db.StockMovements.OrderBy(m => m.Id).ToListAsync());
        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(r => r.QuantityOnHand), Is.EqualTo(new[] { -0.5m, 98m }));
            Assert.That(movements.Select(m => (m.LocationId, m.Quantity)), Is.EqualTo(new[] { ((int?)301, -1.5m), ((int?)null, -2m) }));
            Assert.That(
                movements.Select(m => (m.ReasonCode, m.ReferenceType, m.ReferenceId, m.ReferenceNumber)).Distinct(),
                Is.EqualTo(new[] { (StockMovementReason.SupplierReturn, (StockMovementReferenceType?)StockMovementReferenceType.PurchaseOrder, (int?)null, "SR-20261227-0001") }));
        });
    }

    /// <summary>
    /// Seeds the Sofia warehouse and the given products.
    /// </summary>
    private Task SeedProductsAsync(params Product[] products) =>
        SeedAsync([new WarehouseEntity { Id = WarehouseId, Code = "WH-SOFIA", Name = "Sofia Central Warehouse" }, .. products]);

    /// <summary>
    /// Builds a stock row, on its own batch when it has an expiry date.
    /// </summary>
    private static StockLevel NewStock(int id, int productId, decimal onHand, decimal reserved = 0m, DateOnly? expires = null) => new()
    {
        Id = id,
        ProductId = productId,
        WarehouseId = WarehouseId,
        QuantityOnHand = onHand,
        QuantityReserved = reserved,
        Batch = expires is null ? null : new Batch { ProductId = productId, BatchNumber = $"LOT-{id}", ExpiryDate = expires }
    };

    /// <summary>
    /// Builds shipment 31 of sales order 41 with one line per product.
    /// </summary>
    private static ShipmentDispatchedEvent NewShipment(params (int ProductId, decimal Quantity)[] lines) => new()
    {
        ShipmentId = 31,
        ShipmentNumber = "SH-20261227-0001",
        SalesOrderId = 41,
        SalesOrderNumber = "SO-20261227-0001",
        WarehouseId = WarehouseId,
        DispatchedByUserId = 7,
        DispatchedAtUtc = OccurredAt,
        Lines = [.. lines.Select((line, index) => new ShipmentDispatchedLine { ShipmentLineId = index + 1, ProductId = line.ProductId, Quantity = line.Quantity })]
    };

    /// <summary>
    /// Builds the reservation of a pick list of sales order 41.
    /// </summary>
    private static StockReservationRequestedEvent NewReservation(params (int PickListLineId, int ProductId, decimal Quantity)[] lines) => new()
    {
        PickListId = 91,
        PickListNumber = "PL-20261227-0001",
        SalesOrderId = 41,
        SalesOrderNumber = "SO-20261227-0001",
        RequestedByUserId = 7,
        RequestedAtUtc = OccurredAt,
        Lines = NewReservationLines(lines)
    };

    /// <summary>
    /// Builds a release for a pick list of sales order 41.
    /// </summary>
    private static StockReservationReleasedEvent NewRelease(params (int PickListLineId, int ProductId, decimal Quantity)[] lines) => new()
    {
        PickListId = 91,
        PickListNumber = "PL-20261227-0001",
        SalesOrderId = 41,
        ReleasedByUserId = 7,
        ReleasedAtUtc = OccurredAt,
        Lines = NewReservationLines(lines)
    };

    /// <summary>
    /// Builds pick list lines in the Sofia warehouse.
    /// </summary>
    private static List<StockReservationLine> NewReservationLines((int PickListLineId, int ProductId, decimal Quantity)[] lines) =>
        [.. lines.Select(line => new StockReservationLine { PickListLineId = line.PickListLineId, ProductId = line.ProductId, WarehouseId = WarehouseId, Quantity = line.Quantity })];

    /// <summary>
    /// Reads the stock rows of a product, oldest first.
    /// </summary>
    private Task<List<StockLevel>> ReadStockAsync(int productId) =>
        QueryAsync(db => db.StockLevels.Where(s => s.ProductId == productId).OrderBy(s => s.Id).ToListAsync());

    /// <summary>
    /// Reads the reserved quantity of every stock row, oldest row first.
    /// </summary>
    private Task<decimal[]> ReadReservedAsync() =>
        QueryAsync(db => db.StockLevels.OrderBy(s => s.Id).Select(s => s.QuantityReserved).ToArrayAsync());
}
