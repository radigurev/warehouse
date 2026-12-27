using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Inventory.API.Consumers;
using Warehouse.Inventory.API.Interfaces.Stock;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Inventory.API.Tests.Unit.Consumers;

/// <summary>
/// Covers the negative stock warning and the repeated attempt of <see cref="InventoryStockEventsConsumer"/>.
/// </summary>
[TestFixture]
[Category("SDD-INV-002")]
public sealed class InventoryStockEventsConsumerTests : InventoryTestBase
{
    private Mock<ILogger<InventoryStockEventsConsumer>> _mockLogger = null!;
    private InventoryStockEventsConsumer _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockLogger = new Mock<ILogger<InventoryStockEventsConsumer>>();
        _sut = new InventoryStockEventsConsumer(
            Context,
            new Mock<IStockMovementService>().Object,
            new Mock<ISequenceGenerator>().Object,
            _mockLogger.Object);
    }

    [TestCase(10, 0)]
    [TestCase(1, 1)]
    public async Task Consume_Shipment_WarnsOnlyWhenItLeavesStockBelowZero(decimal onHand, int expectedWarnings)
    {
        // Arrange
        await SeedStockLevelAsync(productId: 1, warehouseId: 1, quantityOnHand: onHand);
        await SeedStockLevelAsync(productId: 1, warehouseId: 1, quantityOnHand: -0.8m);

        // Act
        await _sut.Consume(NewShipmentContext(quantity: 2.5m));

        // Assert
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Exactly(expectedWarnings));
    }

    [Test]
    public async Task Consume_FirstSaveFailed_NextAttemptBooksOnce()
    {
        // Arrange
        await SeedStockLevelAsync(productId: 1, warehouseId: 1, quantityOnHand: 10m);
        ConsumeContext<ShipmentDispatchedEvent> shipment = NewShipmentContext(quantity: 2.5m);
        bool hasFailed = false;
        Context.SavingChanges += (_, _) =>
        {
            if (hasFailed)
                return;

            hasFailed = true;
            throw new DbUpdateException("Connection lost");
        };

        // Act
        Assert.That(() => _sut.Consume(shipment), Throws.TypeOf<DbUpdateException>());
        await _sut.Consume(shipment);

        // Assert
        StockMovement movement = await Context.StockMovements.AsNoTracking().SingleAsync();
        StockLevel row = await Context.StockLevels.AsNoTracking().SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(movement.Quantity, Is.EqualTo(-2.5m));
            Assert.That(row.QuantityOnHand, Is.EqualTo(7.5m));
        });
    }

    /// <summary>
    /// Builds the delivery of a shipment with one line of product 1 from warehouse 1.
    /// </summary>
    private static ConsumeContext<ShipmentDispatchedEvent> NewShipmentContext(decimal quantity)
    {
        ShipmentDispatchedEvent shipment = new()
        {
            ShipmentId = 31,
            ShipmentNumber = "SH-20261227-0001",
            SalesOrderId = 41,
            SalesOrderNumber = "SO-20261227-0001",
            WarehouseId = 1,
            DispatchedByUserId = 7,
            DispatchedAtUtc = new DateTime(2026, 12, 27, 9, 15, 0, DateTimeKind.Utc),
            Lines = [new ShipmentDispatchedLine { ShipmentLineId = 1, ProductId = 1, Quantity = quantity }]
        };

        Mock<ConsumeContext<ShipmentDispatchedEvent>> mockContext = new();
        mockContext.Setup(c => c.Message).Returns(shipment);
        mockContext.Setup(c => c.CancellationToken).Returns(CancellationToken.None);
        return mockContext.Object;
    }
}
