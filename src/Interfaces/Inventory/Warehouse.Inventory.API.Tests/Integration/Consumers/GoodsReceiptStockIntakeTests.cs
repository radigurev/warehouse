using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Enums;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Inventory.API.Tests.Integration.Consumers;

/// <summary>
/// Covers how goods receipts published by Purchasing become batches, stock and movements.
/// </summary>
[TestFixture]
[Category("SDD-INV-005")]
public sealed class GoodsReceiptStockIntakeTests : InventoryApiTestBase
{
    private static readonly DateTime ReceivedAt = new(2026, 4, 9, 8, 30, 0, DateTimeKind.Utc);
    private static readonly DateOnly Manufactured = new(2026, 3, 1);
    private static readonly DateOnly Expires = new(2027, 3, 1);

    [Test]
    public async Task GoodsReceiptCompleted_DeliveredTwice_BooksStockOnce()
    {
        // Arrange
        await SeedStockAsync();
        GoodsReceiptCompletedEvent receipt = NewReceipt(NewLine(701, "LOT-2026-001", 80m));

        // Act
        await DeliverAsync(receipt);
        await DeliverAsync(receipt);

        // Assert
        await AssertLine701BookedOnceAsync(userId: 7);
    }

    [Test]
    public async Task GoodsReceiptLineAccepted_DeliveredTwiceThenInCompletedReceipt_BooksStockOnce()
    {
        // Arrange
        await SeedStockAsync();
        GoodsReceiptLineAcceptedEvent accepted = new()
        {
            GoodsReceiptId = 61,
            GoodsReceiptLineId = 701,
            ProductId = 101,
            WarehouseId = 201,
            LocationId = 301,
            Quantity = 80m,
            BatchNumber = "LOT-2026-001",
            ManufacturingDate = Manufactured,
            ExpiryDate = Expires,
            PurchaseOrderNumber = "PO-2026-002",
            GoodsReceiptNumber = "GR-20260409-0001",
            AcceptedByUserId = 8,
            AcceptedAtUtc = ReceivedAt
        };

        // Act
        await DeliverAsync(accepted);
        await DeliverAsync(accepted);
        await DeliverAsync(NewReceipt(NewLine(701, "LOT-2026-001", 80m)));

        // Assert
        await AssertLine701BookedOnceAsync(userId: 8);
    }

    [Test]
    public async Task GoodsReceiptCompleted_NoBatchNumber_BooksOnGeneratedBatch()
    {
        // Arrange
        await SeedStockAsync();

        // Act
        await DeliverAsync(NewReceipt(NewLine(701, null, 80m)));

        // Assert
        Batch batch = await QueryAsync(db => db.Batches.SingleAsync());
        StockLevel level = await QueryAsync(db => db.StockLevels.SingleAsync(l => l.BatchId == batch.Id));
        Assert.Multiple(() =>
        {
            Assert.That(batch.BatchNumber, Is.EqualTo("PROD-001-202612-001"));
            Assert.That(level.QuantityOnHand, Is.EqualTo(80m));
        });
    }

    [Test]
    public async Task GoodsReceiptCompleted_SeveralLines_SkipsUnknownProductAndSharesBatch()
    {
        // Arrange
        await SeedStockAsync();
        GoodsReceiptCompletedLine unknownProduct = NewLine(701, "LOT-2026-001", 10m) with { ProductId = 999 };

        // Act
        await DeliverAsync(NewReceipt(unknownProduct, NewLine(702, "LOT-2026-001", 80m), NewLine(703, "LOT-2026-001", 40m)));

        // Assert
        Batch batch = await QueryAsync(db => db.Batches.SingleAsync());
        StockLevel level = await QueryAsync(db => db.StockLevels.SingleAsync(l => l.BatchId == batch.Id));
        List<StockMovement> movements = await QueryAsync(db => db.StockMovements.ToListAsync());
        Assert.Multiple(() =>
        {
            Assert.That(level.QuantityOnHand, Is.EqualTo(120m));
            Assert.That(movements.Select(m => (m.ReferenceId, m.Quantity)), Is.EquivalentTo(new[] { ((int?)702, 80m), ((int?)703, 40m) }));
        });
    }

    /// <summary>
    /// Builds a completed receipt of the given lines onto the seeded shelf.
    /// </summary>
    private static GoodsReceiptCompletedEvent NewReceipt(params GoodsReceiptCompletedLine[] lines) => new()
    {
        GoodsReceiptId = 61,
        GoodsReceiptNumber = "GR-20260409-0001",
        PurchaseOrderId = 71,
        PurchaseOrderNumber = "PO-2026-002",
        WarehouseId = 201,
        LocationId = 301,
        ReceivedByUserId = 7,
        ReceivedAtUtc = ReceivedAt,
        Lines = lines
    };

    /// <summary>
    /// Builds a receipt line for the seeded product.
    /// </summary>
    private static GoodsReceiptCompletedLine NewLine(int lineId, string? batchNumber, decimal quantity) => new()
    {
        GoodsReceiptLineId = lineId,
        ProductId = 101,
        Quantity = quantity,
        BatchNumber = batchNumber,
        ManufacturingDate = Manufactured,
        ExpiryDate = Expires
    };

    /// <summary>
    /// Publishes an event and waits until the service has finished with this delivery.
    /// </summary>
    private async Task DeliverAsync<TEvent>(TEvent message) where TEvent : class
    {
        Guid messageId = Guid.NewGuid();
        await MessageBus.Bus.Publish(message, context => context.MessageId = messageId, CancellationToken.None);
        Assert.That(await MessageBus.Consumed.Any<TEvent>(delivery => delivery.Context.MessageId == messageId), Is.True);
    }

    /// <summary>
    /// Checks that receipt line 701 left one batch, one movement and 80 pieces beside the 100 already there.
    /// </summary>
    private async Task AssertLine701BookedOnceAsync(int userId)
    {
        Batch batch = await QueryAsync(db => db.Batches.SingleAsync());
        StockMovement movement = await QueryAsync(db => db.StockMovements.SingleAsync());
        List<StockLevel> levels = await QueryAsync(db => db.StockLevels.ToListAsync());

        Assert.Multiple(() =>
        {
            Assert.That(batch.ProductId, Is.EqualTo(101));
            Assert.That(batch.BatchNumber, Is.EqualTo("LOT-2026-001"));
            Assert.That(batch.ManufacturingDate, Is.EqualTo(Manufactured));
            Assert.That(batch.ExpiryDate, Is.EqualTo(Expires));
            Assert.That(batch.CreatedByUserId, Is.EqualTo(userId));

            Assert.That(
                levels.Select(l => (l.ProductId, l.WarehouseId, l.LocationId, l.BatchId, l.QuantityOnHand)),
                Is.EquivalentTo(new[] { (101, 201, (int?)301, (int?)null, 100m), (101, 201, (int?)301, (int?)batch.Id, 80m) }));

            Assert.That(
                (movement.ProductId, movement.WarehouseId, movement.LocationId, movement.BatchId, movement.Quantity),
                Is.EqualTo((101, 201, (int?)301, (int?)batch.Id, 80m)));
            Assert.That(movement.ReasonCode, Is.EqualTo(StockMovementReason.Receipt));
            Assert.That(movement.ReferenceType, Is.EqualTo(StockMovementReferenceType.PurchaseOrder));
            Assert.That(movement.ReferenceId, Is.EqualTo(701));
            Assert.That(movement.ReferenceNumber, Is.EqualTo("PO-2026-002"));
            Assert.That(movement.CreatedByUserId, Is.EqualTo(userId));
            Assert.That(movement.CreatedAtUtc, Is.EqualTo(ReceivedAt));
        });
    }
}
