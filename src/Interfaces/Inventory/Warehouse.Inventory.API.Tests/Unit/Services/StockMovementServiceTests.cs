using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Warehouse.Common.Enums;
using Warehouse.Common.Models;
using Warehouse.Common.Validation;
using Warehouse.Correlation;
using Warehouse.Inventory.API.Services.Stock;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.API.Validators.Chain;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Requests.Inventory;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Inventory.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for stock movement recording and search operations.
/// <para>Links to specification SDD-INV-002.</para>
/// </summary>
[TestFixture]
[Category("SDD-INV-002")]
public sealed class StockMovementServiceTests : InventoryTestBase
{
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private StockMovementService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();
        ValidationChain<RecordStockMovementRequest> validationChain = new(new IChainValidator<RecordStockMovementRequest>[]
        {
            new ProductExistsValidator(Context),
            new BatchTrackingValidator(Context),
            new WarehouseExistsValidator(Context),
            new SufficientStockValidator(Context)
        });
        _sut = new StockMovementService(Context, Mapper, _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object, validationChain, NullLogger<StockMovementService>.Instance);
    }

    [Test]
    public async Task RecordAsync_ValidRequest_ReturnsMovementAndUpdatesStock()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        RecordStockMovementRequest request = new()
        {
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 50m,
            ReasonCode = StockMovementReason.Receipt
        };

        // Act
        Result<StockMovementDto> result = await _sut.RecordAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Quantity.Should().Be(50m);
        result.Value.ReasonCode.Should().Be("Receipt");

        StockLevel? stockLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id)
            .ConfigureAwait(false);
        stockLevel.Should().NotBeNull();
        stockLevel!.QuantityOnHand.Should().Be(50m);
    }

    [Test]
    public async Task RecordAsync_ExistingStockLevel_AddsToQuantity()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 100m).ConfigureAwait(false);
        RecordStockMovementRequest request = new()
        {
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 25m,
            ReasonCode = StockMovementReason.Receipt
        };

        // Act
        Result<StockMovementDto> result = await _sut.RecordAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        StockLevel? stockLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id)
            .ConfigureAwait(false);
        stockLevel!.QuantityOnHand.Should().Be(125m);
    }

    [Test]
    public async Task RecordAsync_InvalidProduct_ReturnsError()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        RecordStockMovementRequest request = new()
        {
            ProductId = 9999,
            WarehouseId = warehouse.Id,
            Quantity = 10m,
            ReasonCode = StockMovementReason.Receipt
        };

        // Act
        Result<StockMovementDto> result = await _sut.RecordAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("INVALID_PRODUCT");
        result.StatusCode.Should().Be(400);
    }

    [TestCase(10, false)]
    [TestCase(-10, true)]
    public async Task RecordAsync_InvalidWarehouse_ReturnsError(decimal quantity, bool allowNegativeStock)
    {
        // Arrange
        Product product = await SeedProductAsync().ConfigureAwait(false);
        RecordStockMovementRequest request = new()
        {
            ProductId = product.Id,
            WarehouseId = 9999,
            Quantity = quantity,
            ReasonCode = StockMovementReason.Receipt
        };

        // Act
        Result<StockMovementDto> result = await _sut.RecordAsync(request, 1, CancellationToken.None, allowNegativeStock).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("INVALID_WAREHOUSE");
        result.StatusCode.Should().Be(400);
    }

    [Test]
    public async Task RecordAsync_DeletedProduct_ReturnsInvalidProduct()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync(isDeleted: true, isActive: false).ConfigureAwait(false);
        RecordStockMovementRequest request = new()
        {
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 10m,
            ReasonCode = StockMovementReason.Receipt
        };

        // Act
        Result<StockMovementDto> result = await _sut.RecordAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("INVALID_PRODUCT");
    }

    [Test]
    [Category("CHG-FEAT-008")]
    public async Task StockMovementService_RecordAsync_WithDuplicateSourceEventId_ReturnsExistingMovement()
    {
        // Arrange — Covers CHG-FEAT-008 §2.5 Rule B15.
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 0m).ConfigureAwait(false);
        const string sourceEventId = "MaterialConsumption:42";
        StockMovement seeded = new()
        {
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = -5m,
            ReasonCode = StockMovementReason.ProductionConsumption,
            SourceEventId = sourceEventId,
            ReferenceNumber = "MO-20260523-0001",
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 99
        };
        Context.StockMovements.Add(seeded);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        int seededId = seeded.Id;

        RecordStockMovementRequest request = new()
        {
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = -5m,
            ReasonCode = StockMovementReason.ProductionConsumption,
            SourceEventId = sourceEventId,
            ReferenceNumber = "MO-20260523-0001"
        };

        // Act
        Result<StockMovementDto> result = await _sut.RecordAsync(request, 99, CancellationToken.None).ConfigureAwait(false);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Id.Should().Be(seededId);
            int total = await Context.StockMovements.CountAsync(CancellationToken.None).ConfigureAwait(false);
            total.Should().Be(1);
            _mockPublishEndpoint.Verify(
                p => p.Publish(It.IsAny<object>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }

    [Test]
    [Category("CHG-FEAT-008")]
    public async Task StockMovementService_RecordAsync_WithNullSourceEventId_AlwaysInsertsNewRow()
    {
        // Arrange — Covers CHG-FEAT-008 §2.5 Rule B17.
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        RecordStockMovementRequest request = new()
        {
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 10m,
            ReasonCode = StockMovementReason.Receipt,
            SourceEventId = null
        };

        // Act
        Result<StockMovementDto> first = await _sut.RecordAsync(request, 1, CancellationToken.None).ConfigureAwait(false);
        Result<StockMovementDto> second = await _sut.RecordAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            first.IsSuccess.Should().BeTrue();
            second.IsSuccess.Should().BeTrue();
            first.Value!.Id.Should().NotBe(second.Value!.Id);
            int total = await Context.StockMovements.CountAsync(CancellationToken.None).ConfigureAwait(false);
            total.Should().Be(2);
        }
    }

    [Test]
    [Category("CHG-FEAT-008")]
    [Ignore("Unique-filtered-index race cannot be deterministically simulated under EF InMemory (no constraint enforcement) and Sqlite (no filtered-index support). Verified at integration level against SQL Server. See CHG-FEAT-008 §2.5 B16 and Open Question Q2.")]
    public Task StockMovementService_RecordAsync_DbUpdateExceptionOnSourceEventIndex_ReQueriesAndReturnsSuccess()
    {
        // Arrange — Covers CHG-FEAT-008 §2.5 Rule B16.
        // Marked Ignore: the EF InMemory provider does not enforce unique indexes, and Sqlite
        // does not support filtered indexes — both of which would be required to fault SaveChangesAsync
        // with a DbUpdateException whose inner exception references IX_StockMovement_SourceEventId_Unique.
        return Task.CompletedTask;
    }

    [Test]
    public async Task SearchAsync_WithProductFilter_ReturnsFilteredResults()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product1 = await SeedProductAsync(code: "MOV-P1").ConfigureAwait(false);
        Product product2 = await SeedProductAsync(code: "MOV-P2").ConfigureAwait(false);

        Context.StockMovements.Add(new StockMovement { ProductId = product1.Id, WarehouseId = warehouse.Id, Quantity = 10m, ReasonCode = StockMovementReason.Receipt, CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1 });
        Context.StockMovements.Add(new StockMovement { ProductId = product1.Id, WarehouseId = warehouse.Id, Quantity = 20m, ReasonCode = StockMovementReason.Receipt, CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1 });
        Context.StockMovements.Add(new StockMovement { ProductId = product2.Id, WarehouseId = warehouse.Id, Quantity = 5m, ReasonCode = StockMovementReason.Receipt, CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1 });
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        SearchStockMovementsRequest request = new() { ProductId = product1.Id, Page = 1, PageSize = 10 };

        // Act
        Result<PaginatedResponse<StockMovementDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalCount.Should().Be(2);
    }
}
