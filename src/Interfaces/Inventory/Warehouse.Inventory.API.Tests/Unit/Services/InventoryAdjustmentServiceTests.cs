using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Inventory.API.Services.Stock;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Requests.Inventory;

namespace Warehouse.Inventory.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for inventory adjustment state machine: create, approve, reject, and apply.
/// <para>Links to specification SDD-INV-002.</para>
/// </summary>
[TestFixture]
[Category("SDD-INV-002")]
public sealed class InventoryAdjustmentServiceTests : InventoryTestBase
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private static readonly DateTime ReceivedAt = new(2026, 12, 20, 8, 0, 0, DateTimeKind.Utc);

    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private InventoryAdjustmentService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();
        _sut = new InventoryAdjustmentService(Context, Mapper, _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object);
    }

    [Test]
    public async Task CreateAsync_ValidRequest_ReturnsAdjustmentWithPendingStatus()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        CreateAdjustmentRequest request = new()
        {
            WarehouseId = warehouse.Id,
            Reason = "Cycle count discrepancy",
            Lines =
            [
                new CreateAdjustmentLineRequest { ProductId = product.Id, ActualQuantity = 95m }
            ]
        };

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be("Pending");
        result.Value.Reason.Should().Be("Cycle count discrepancy");
        result.Value.Lines.Should().HaveCount(1);
    }

    [Test]
    public async Task GetByIdAsync_ExistingAdjustment_ReturnsAdjustment()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        InventoryAdjustment adjustment = await SeedAdjustmentAsync("Pending", warehouse.Id, product.Id).ConfigureAwait(false);

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.GetByIdAsync(adjustment.Id, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Id.Should().Be(adjustment.Id);
    }

    [Test]
    public async Task GetByIdAsync_NonExistent_ReturnsNotFound()
    {
        // Arrange
        int nonExistentId = 9999;

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.GetByIdAsync(nonExistentId, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("ADJUSTMENT_NOT_FOUND");
        result.StatusCode.Should().Be(404);
    }

    [Test]
    public async Task ApproveAsync_PendingAdjustment_SetsApprovedStatus()
    {
        // Arrange
        InventoryAdjustment adjustment = await SeedAdjustmentAsync("Pending").ConfigureAwait(false);
        ApproveAdjustmentRequest request = new() { Notes = "Looks correct" };

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.ApproveAsync(adjustment.Id, request, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be("Approved");
    }

    [Test]
    public async Task ApproveAsync_NonPendingAdjustment_ReturnsInvalidStatus()
    {
        // Arrange
        InventoryAdjustment adjustment = await SeedAdjustmentAsync("Approved").ConfigureAwait(false);
        ApproveAdjustmentRequest request = new();

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.ApproveAsync(adjustment.Id, request, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("ADJUSTMENT_NOT_PENDING");
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task RejectAsync_PendingAdjustment_SetsRejectedStatus()
    {
        // Arrange
        InventoryAdjustment adjustment = await SeedAdjustmentAsync("Pending").ConfigureAwait(false);
        RejectAdjustmentRequest request = new() { Notes = "Incorrect counts" };

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.RejectAsync(adjustment.Id, request, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be("Rejected");
    }

    [Test]
    public async Task RejectAsync_NonPendingAdjustment_ReturnsInvalidStatus()
    {
        // Arrange
        InventoryAdjustment adjustment = await SeedAdjustmentAsync("Rejected").ConfigureAwait(false);
        RejectAdjustmentRequest request = new() { Notes = "Already rejected" };

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.RejectAsync(adjustment.Id, request, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("ADJUSTMENT_NOT_PENDING");
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task ApplyAsync_ApprovedAdjustment_SetsAppliedStatusAndUpdatesStock()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 100m).ConfigureAwait(false);
        InventoryAdjustment adjustment = await SeedAdjustmentAsync("Approved", warehouse.Id, product.Id).ConfigureAwait(false);

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.ApplyAsync(adjustment.Id, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be("Applied");
    }

    [Test]
    public async Task ApplyAsync_NonApprovedAdjustment_ReturnsInvalidStatus()
    {
        // Arrange
        InventoryAdjustment adjustment = await SeedAdjustmentAsync("Pending").ConfigureAwait(false);

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.ApplyAsync(adjustment.Id, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("ADJUSTMENT_NOT_APPROVED");
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task ApplyAsync_NotFound_ReturnsNotFound()
    {
        // Arrange
        int nonExistentId = 9999;

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.ApplyAsync(nonExistentId, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("ADJUSTMENT_NOT_FOUND");
        result.StatusCode.Should().Be(404);
    }

    [Test]
    public async Task CreateAsync_PlaceWithSeveralRows_ExpectsTheTotal()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        StorageLocation shelf = await SeedLocationAsync(warehouse.Id).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 0m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 4m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 0m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, shelf.Id, quantityOnHand: 7m).ConfigureAwait(false);
        CreateAdjustmentRequest request = new()
        {
            WarehouseId = warehouse.Id,
            Reason = "Damaged in storage",
            Lines = [new CreateAdjustmentLineRequest { ProductId = product.Id, ActualQuantity = 3m }]
        };

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.Value!.Lines.Single().ExpectedQuantity.Should().Be(4m);
    }

    [Test]
    public async Task ApplyAsync_ShortageOverSeveralRows_TakesEarliestExpiryFirstExpiredLast()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedBatchRowAsync(warehouse.Id, await SeedDatedBatchAsync(product.Id, "EXPIRED", Today.AddDays(-1)).ConfigureAwait(false), 5m).ConfigureAwait(false);
        StockLevel undated = await SeedBatchRowAsync(warehouse.Id, await SeedBatchAsync(product.Id, "UNDATED").ConfigureAwait(false), 5m).ConfigureAwait(false);
        StockLevel later = await SeedBatchRowAsync(warehouse.Id, await SeedDatedBatchAsync(product.Id, "IN-30-DAYS", Today.AddDays(30)).ConfigureAwait(false), 5m).ConfigureAwait(false);
        StockLevel sooner = await SeedBatchRowAsync(warehouse.Id, await SeedDatedBatchAsync(product.Id, "IN-10-DAYS", Today.AddDays(10)).ConfigureAwait(false), 5m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: -1m).ConfigureAwait(false);
        int adjustmentId = await SeedApprovedLineAsync(warehouse.Id, product.Id, expected: 19m, actual: 7m).ConfigureAwait(false);

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.ApplyAsync(adjustmentId, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        (await ReadOnHandAsync().ConfigureAwait(false)).Should().Equal(5m, 2m, 0m, 0m, 0m);
        (await ReadMovementsAsync().ConfigureAwait(false)).Should().BeEquivalentTo(new[] { (1m, null), (-5m, sooner.BatchId), (-5m, later.BatchId), (-3m, undated.BatchId) });
    }

    [Test]
    public async Task ApplyAsync_ShortageAbovePlaceTotal_ReturnsConflictAndBooksNothing()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 5m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 3m).ConfigureAwait(false);
        int adjustmentId = await SeedApprovedLineAsync(warehouse.Id, product.Id, expected: 20m, actual: 10m).ConfigureAwait(false);

        // Act
        Result<InventoryAdjustmentDetailDto> result = await _sut.ApplyAsync(adjustmentId, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.ErrorCode.Should().Be("INSUFFICIENT_STOCK");
        result.StatusCode.Should().Be(409);
        Context.ChangeTracker.HasChanges().Should().BeFalse();
        (await ReadOnHandAsync().ConfigureAwait(false)).Should().Equal(5m, 3m);
        (await ReadMovementsAsync().ConfigureAwait(false)).Should().BeEmpty();
    }

    [TestCase(12)]
    [TestCase(10)]
    [TestCase(8)]
    [TestCase(3)]
    public async Task ApplyAsync_RowBelowZero_IsRaisedToZeroFirst(decimal counted)
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: -4m).ConfigureAwait(false);
        StockLevel batchRow = await SeedBatchRowAsync(warehouse.Id, await SeedBatchAsync(product.Id).ConfigureAwait(false), 10m).ConfigureAwait(false);
        int adjustmentId = await SeedApprovedLineAsync(warehouse.Id, product.Id, expected: 6m, actual: counted).ConfigureAwait(false);

        // Act
        await _sut.ApplyAsync(adjustmentId, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        (await ReadOnHandAsync().ConfigureAwait(false)).Should().Equal(0m, counted);
        (decimal Quantity, int? BatchId)[] expected = [(4m, null), (counted - 10m, batchRow.BatchId)];
        (await ReadMovementsAsync().ConfigureAwait(false)).Should().BeEquivalentTo(expected.Where(m => m.Quantity != 0m));
    }

    [Test]
    public async Task ApplyAsync_Surplus_GoesToNewestBatch()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        Batch older = await SeedBatchAsync(product.Id, "PROD-001-202612-001").ConfigureAwait(false);
        Batch newer = await SeedBatchAsync(product.Id, "PROD-001-202612-002").ConfigureAwait(false);
        Batch newest = await SeedBatchAsync(product.Id, "PROD-001-202612-003").ConfigureAwait(false);
        older.CreatedAtUtc = ReceivedAt.AddDays(-1);
        newer.CreatedAtUtc = ReceivedAt;
        newest.CreatedAtUtc = ReceivedAt;
        await SeedBatchRowAsync(warehouse.Id, newest, 28m).ConfigureAwait(false);
        await SeedBatchRowAsync(warehouse.Id, newer, 0m).ConfigureAwait(false);
        await SeedBatchRowAsync(warehouse.Id, older, 5m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 2m).ConfigureAwait(false);
        int adjustmentId = await SeedApprovedLineAsync(warehouse.Id, product.Id, expected: 35m, actual: 38m).ConfigureAwait(false);

        // Act
        await _sut.ApplyAsync(adjustmentId, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        (await ReadOnHandAsync().ConfigureAwait(false)).Should().Equal(31m, 0m, 5m, 2m);
        (await ReadMovementsAsync().ConfigureAwait(false)).Should().Equal((3m, newest.Id));
    }

    [Test]
    public async Task ApplyAsync_SurplusWithoutStockRow_AddsRowWithoutBatch()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        int adjustmentId = await SeedApprovedLineAsync(warehouse.Id, product.Id, expected: 0m, actual: 3m).ConfigureAwait(false);

        // Act
        await _sut.ApplyAsync(adjustmentId, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        StockLevel row = await Context.StockLevels.AsNoTracking().SingleAsync().ConfigureAwait(false);
        (row.QuantityOnHand, row.LocationId, row.BatchId).Should().Be((3m, null, null));
        (await ReadMovementsAsync().ConfigureAwait(false)).Should().Equal((3m, null));
    }

    /// <summary>
    /// Seeds a batch with an expiry date.
    /// </summary>
    private async Task<Batch> SeedDatedBatchAsync(int productId, string batchNumber, DateOnly expiryDate)
    {
        Batch batch = await SeedBatchAsync(productId, batchNumber).ConfigureAwait(false);
        batch.ExpiryDate = expiryDate;
        return batch;
    }

    /// <summary>
    /// Seeds a stock row without a location for a batch.
    /// </summary>
    private async Task<StockLevel> SeedBatchRowAsync(int warehouseId, Batch batch, decimal quantityOnHand)
    {
        StockLevel row = await SeedStockLevelAsync(batch.ProductId, warehouseId, quantityOnHand: quantityOnHand).ConfigureAwait(false);
        row.BatchId = batch.Id;
        return row;
    }

    /// <summary>
    /// Saves an approved adjustment with one line, empties the change tracker and returns the adjustment's id.
    /// </summary>
    private async Task<int> SeedApprovedLineAsync(int warehouseId, int productId, decimal expected, decimal actual)
    {
        InventoryAdjustment adjustment = await SeedAdjustmentAsync("Approved", warehouseId, productId).ConfigureAwait(false);
        InventoryAdjustmentLine line = adjustment.Lines.Single();
        line.ExpectedQuantity = expected;
        line.ActualQuantity = actual;
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        Context.ChangeTracker.Clear();
        return adjustment.Id;
    }

    /// <summary>
    /// Reads the saved quantity on hand of every stock row in the order they were seeded.
    /// </summary>
    private async Task<List<decimal>> ReadOnHandAsync() =>
        await Context.StockLevels.AsNoTracking().OrderBy(s => s.Id).Select(s => s.QuantityOnHand).ToListAsync().ConfigureAwait(false);

    /// <summary>
    /// Reads the quantity and batch of every saved stock movement.
    /// </summary>
    private async Task<List<(decimal Quantity, int? BatchId)>> ReadMovementsAsync()
    {
        List<StockMovement> movements = await Context.StockMovements.AsNoTracking().OrderBy(m => m.Id).ToListAsync().ConfigureAwait(false);
        return movements.Select(m => (m.Quantity, m.BatchId)).ToList();
    }
}
