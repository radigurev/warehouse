using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Warehouse.Common.Enums;
using Warehouse.Common.Models;
using Warehouse.Common.Validation;
using Warehouse.Correlation;
using Warehouse.Inventory.API.Consumers;
using Warehouse.Inventory.API.Services.Stock;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.API.Validators.Chain;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Inventory.API.Tests.Integration.Consumers;

/// <summary>
/// Integration tests that exercise the production-event consumers against the real
/// <see cref="StockMovementService"/> and EF Core InMemory provider.
/// <para>Links to specification CHG-FEAT-008 §2.3, §2.4, §2.5, §2.7.</para>
/// </summary>
[TestFixture]
[Category("CHG-FEAT-008")]
public sealed class ProductionEventConsumersIntegrationTests : InventoryTestBase
{
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private StockMovementService _service = null!;
    private MaterialConsumedEventConsumer _consumptionConsumer = null!;
    private ProductionOutputEventConsumer _outputConsumer = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();

        ValidationChain<Warehouse.ServiceModel.Requests.Inventory.RecordStockMovementRequest> validationChain =
            new(new IChainValidator<Warehouse.ServiceModel.Requests.Inventory.RecordStockMovementRequest>[]
            {
                new ProductExistsValidator(Context),
                new BatchTrackingValidator(Context),
                new WarehouseExistsValidator(Context),
                new SufficientStockValidator(Context)
            });

        _service = new StockMovementService(
            Context,
            Mapper,
            _mockPublishEndpoint.Object,
            _mockCorrelationIdAccessor.Object,
            validationChain,
            NullLogger<StockMovementService>.Instance);

        _consumptionConsumer = new MaterialConsumedEventConsumer(
            _service, Context, NullLogger<MaterialConsumedEventConsumer>.Instance);

        _outputConsumer = new ProductionOutputEventConsumer(
            _service, NullLogger<ProductionOutputEventConsumer>.Instance);
    }

    /// <summary>
    /// Builds a Moq-wrapped <see cref="ConsumeContext{T}"/> around the supplied event.
    /// </summary>
    private static ConsumeContext<T> BuildContext<T>(T message) where T : class
    {
        Mock<ConsumeContext<T>> mockContext = new();
        mockContext.Setup(c => c.Message).Returns(message);
        mockContext.Setup(c => c.CancellationToken).Returns(CancellationToken.None);
        return mockContext.Object;
    }

    [Test]
    public async Task ProductionConsumption_EndToEnd_DecrementsInventoryStock()
    {
        // Arrange — Covers CHG-FEAT-008 §2.3 B7..B9.
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 100m).ConfigureAwait(false);

        MaterialConsumedEvent evt = new()
        {
            ProductionOrderId = 1,
            ProductionOrderNumber = "MO-20260523-0001",
            MaterialConsumptionId = 501,
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 10m,
            ConsumedByUserId = 99,
            ConsumedAtUtc = DateTime.UtcNow,
            CorrelationId = "corr-int-1"
        };

        // Act
        await _consumptionConsumer.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        StockMovement? movement = await Context.StockMovements
            .FirstOrDefaultAsync(m => m.SourceEventId == "MaterialConsumption:501")
            .ConfigureAwait(false);
        StockLevel? stockLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id)
            .ConfigureAwait(false);

        using (new FluentAssertions.Execution.AssertionScope())
        {
            movement.Should().NotBeNull();
            movement!.Quantity.Should().Be(-10m);
            movement.ReasonCode.Should().Be(StockMovementReason.ProductionConsumption);
            movement.ReferenceNumber.Should().Be("MO-20260523-0001");
            movement.SourceEventId.Should().Be("MaterialConsumption:501");
            stockLevel.Should().NotBeNull();
            stockLevel!.QuantityOnHand.Should().Be(90m);
        }
    }

    [Test]
    public async Task ProductionOutput_EndToEnd_IncrementsInventoryStock()
    {
        // Arrange — Covers CHG-FEAT-008 §2.4 B10..B12.
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 50m).ConfigureAwait(false);

        ProductionOutputEvent evt = new()
        {
            ProductionOrderId = 1,
            ProductionOrderNumber = "MO-20260523-0001",
            ProductionOutputId = 802,
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 25m,
            ProducedByUserId = 33,
            ProducedAtUtc = DateTime.UtcNow,
            CorrelationId = "corr-int-2"
        };

        // Act
        await _outputConsumer.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        StockMovement? movement = await Context.StockMovements
            .FirstOrDefaultAsync(m => m.SourceEventId == "ProductionOutput:802")
            .ConfigureAwait(false);
        StockLevel? stockLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id)
            .ConfigureAwait(false);

        using (new FluentAssertions.Execution.AssertionScope())
        {
            movement.Should().NotBeNull();
            movement!.Quantity.Should().Be(25m);
            movement.ReasonCode.Should().Be(StockMovementReason.ProductionOutput);
            movement.SourceEventId.Should().Be("ProductionOutput:802");
            stockLevel.Should().NotBeNull();
            stockLevel!.QuantityOnHand.Should().Be(75m);
        }
    }

    [TestCase(100, 85)]
    [TestCase(15, 0)]
    public async Task ProductionConsumption_DuplicateDelivery_IsIdempotent(decimal onHand, decimal expectedOnHand)
    {
        // Arrange — Covers CHG-FEAT-008 §2.5 B15 and §2.7 B23.
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: onHand).ConfigureAwait(false);

        MaterialConsumedEvent evt = new()
        {
            ProductionOrderId = 1,
            ProductionOrderNumber = "MO-20260523-0001",
            MaterialConsumptionId = 777,
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 15m,
            ConsumedByUserId = 99,
            ConsumedAtUtc = DateTime.UtcNow,
            CorrelationId = "corr-dup"
        };

        // Act
        await _consumptionConsumer.Consume(BuildContext(evt)).ConfigureAwait(false);
        await _consumptionConsumer.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        int rowCount = await Context.StockMovements
            .CountAsync(m => m.SourceEventId == "MaterialConsumption:777")
            .ConfigureAwait(false);
        StockLevel? stockLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id)
            .ConfigureAwait(false);

        using (new FluentAssertions.Execution.AssertionScope())
        {
            rowCount.Should().Be(1);
            stockLevel!.QuantityOnHand.Should().Be(expectedOnHand);
        }
    }

    [Test]
    [Ignore("Unique-filtered-index concurrency race cannot be deterministically simulated under EF InMemory (no constraint enforcement) and Sqlite (no filtered-index support). Verified at integration level against SQL Server. See CHG-FEAT-008 §2.5 B16.")]
    public Task ProductionConsumption_ConcurrentDeliveries_HandledByUniqueIndex()
    {
        // Arrange — Covers CHG-FEAT-008 §2.5 Rule B16 and §2.7 B23 (concurrent path).
        return Task.CompletedTask;
    }

    [Test]
    public async Task ProductionConsumption_BatchTrackedProduct_PersistsBatchOnStockLevel()
    {
        // Arrange — Covers CHG-FEAT-008 §2.7 Rule B24.
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        product.RequiresBatchTracking = true;
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        Batch batch = await SeedBatchAsync(product.Id, "BATCH-PROD-001").ConfigureAwait(false);
        // Seed BOTH a batch-keyed and a warehouse-level stock level — the consumer must touch
        // only the batch-keyed one. The non-batch warehouse-level row is left in place to
        // verify segregation per CHG-FEAT-008 §2.7 B24.
        await SeedStockLevelAsync(product.Id, warehouse.Id, locationId: null, quantityOnHand: 100m).ConfigureAwait(false);
        StockLevel batchSeeded = new()
        {
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            BatchId = batch.Id,
            QuantityOnHand = 50m,
            QuantityReserved = 0m
        };
        Context.StockLevels.Add(batchSeeded);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        MaterialConsumedEvent evt = new()
        {
            ProductionOrderId = 1,
            ProductionOrderNumber = "MO-20260523-0001",
            MaterialConsumptionId = 909,
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 20m,
            BatchId = batch.Id,
            ConsumedByUserId = 99,
            ConsumedAtUtc = DateTime.UtcNow,
            CorrelationId = "corr-batch"
        };

        // Act
        await _consumptionConsumer.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        StockMovement? movement = await Context.StockMovements
            .FirstOrDefaultAsync(m => m.SourceEventId == "MaterialConsumption:909")
            .ConfigureAwait(false);
        StockLevel? batchLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s =>
                s.ProductId == product.Id &&
                s.WarehouseId == warehouse.Id &&
                s.BatchId == batch.Id)
            .ConfigureAwait(false);
        StockLevel? warehouseLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s =>
                s.ProductId == product.Id &&
                s.WarehouseId == warehouse.Id &&
                s.BatchId == null)
            .ConfigureAwait(false);

        using (new FluentAssertions.Execution.AssertionScope())
        {
            movement.Should().NotBeNull();
            movement!.BatchId.Should().Be(batch.Id);
            batchLevel.Should().NotBeNull();
            batchLevel!.QuantityOnHand.Should().Be(30m);
            warehouseLevel.Should().NotBeNull();
            warehouseLevel!.QuantityOnHand.Should().Be(100m);
        }
    }
}
