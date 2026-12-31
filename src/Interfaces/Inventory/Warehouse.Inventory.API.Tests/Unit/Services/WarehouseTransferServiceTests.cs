using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Inventory.API.Services.Warehouse;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Requests.Inventory;

namespace Warehouse.Inventory.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for warehouse transfer state machine: create, complete, cancel.
/// <para>Links to specification SDD-INV-003.</para>
/// </summary>
[TestFixture]
[Category("SDD-INV-003")]
public sealed class WarehouseTransferServiceTests : InventoryTestBase
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private WarehouseTransferService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();
        _sut = new WarehouseTransferService(Context, Mapper, _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object);
    }

    [Test]
    public async Task CreateAsync_ValidRequest_ReturnsDraftTransfer()
    {
        // Arrange
        WarehouseEntity source = await SeedWarehouseAsync(code: "SRC-001", name: "Source WH").ConfigureAwait(false);
        WarehouseEntity destination = await SeedWarehouseAsync(code: "DST-001", name: "Destination WH").ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        CreateTransferRequest request = new()
        {
            SourceWarehouseId = source.Id,
            DestinationWarehouseId = destination.Id,
            Notes = "Routine transfer",
            Lines = [new CreateTransferLineRequest { ProductId = product.Id, Quantity = 50m }]
        };

        // Act
        Result<WarehouseTransferDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be("Draft");
        result.Value.Lines.Should().HaveCount(1);
    }

    [Test]
    public async Task CreateAsync_SameWarehouse_ReturnsBadRequest()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        CreateTransferRequest request = new()
        {
            SourceWarehouseId = warehouse.Id,
            DestinationWarehouseId = warehouse.Id,
            Lines = [new CreateTransferLineRequest { ProductId = product.Id, Quantity = 10m }]
        };

        // Act
        Result<WarehouseTransferDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("TRANSFER_SAME_WAREHOUSE");
        result.StatusCode.Should().Be(400);
    }

    [Test]
    public async Task GetByIdAsync_ExistingTransfer_ReturnsTransfer()
    {
        // Arrange
        WarehouseEntity source = await SeedWarehouseAsync(code: "SRC-002", name: "Source WH 2").ConfigureAwait(false);
        WarehouseEntity destination = await SeedWarehouseAsync(code: "DST-002", name: "Destination WH 2").ConfigureAwait(false);
        WarehouseTransfer transfer = await SeedTransferAsync(source.Id, destination.Id).ConfigureAwait(false);

        // Act
        Result<WarehouseTransferDetailDto> result = await _sut.GetByIdAsync(transfer.Id, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Id.Should().Be(transfer.Id);
        result.Value.Status.Should().Be("Draft");
    }

    [Test]
    public async Task GetByIdAsync_NonExistent_ReturnsNotFound()
    {
        // Arrange
        int nonExistentId = 9999;

        // Act
        Result<WarehouseTransferDetailDto> result = await _sut.GetByIdAsync(nonExistentId, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("TRANSFER_NOT_FOUND");
        result.StatusCode.Should().Be(404);
    }

    [Test]
    public async Task CompleteAsync_DraftTransfer_SetsCompletedStatusAndMovesStock()
    {
        // Arrange
        WarehouseEntity source = await SeedWarehouseAsync(code: "SRC-003", name: "Source WH 3").ConfigureAwait(false);
        WarehouseEntity destination = await SeedWarehouseAsync(code: "DST-003", name: "Destination WH 3").ConfigureAwait(false);
        Product product = await SeedProductAsync(code: "TRANS-P-001").ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, source.Id, quantityOnHand: 100m).ConfigureAwait(false);
        WarehouseTransfer transfer = await SeedTransferAsync(source.Id, destination.Id, productId: product.Id, quantity: 25m).ConfigureAwait(false);
        CompleteTransferRequest request = new() { Notes = "Transfer completed" };

        // Act
        Result<WarehouseTransferDetailDto> result = await _sut.CompleteAsync(transfer.Id, request, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be("Completed");
    }

    [Test]
    public async Task CompleteAsync_SeveralBatches_TakesEarliestExpiryFirstExpiredLast()
    {
        // Arrange
        WarehouseEntity source = await SeedWarehouseAsync(code: "SRC-007", name: "Source WH 7").ConfigureAwait(false);
        WarehouseEntity destination = await SeedWarehouseAsync(code: "DST-007", name: "Destination WH 7").ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedBatchRowAsync(source.Id, await SeedDatedBatchAsync(product.Id, "EXPIRED", Today.AddDays(-1)).ConfigureAwait(false), 4m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, source.Id, quantityOnHand: 4m).ConfigureAwait(false);
        StockLevel later = await SeedBatchRowAsync(source.Id, await SeedDatedBatchAsync(product.Id, "IN-20-DAYS", Today.AddDays(20)).ConfigureAwait(false), 4m).ConfigureAwait(false);
        StockLevel sooner = await SeedBatchRowAsync(source.Id, await SeedDatedBatchAsync(product.Id, "IN-10-DAYS", Today.AddDays(10)).ConfigureAwait(false), 4m).ConfigureAwait(false);
        await SeedBatchRowAsync(source.Id, await SeedDatedBatchAsync(product.Id, "BELOW-ZERO", Today.AddDays(1)).ConfigureAwait(false), -1m).ConfigureAwait(false);
        WarehouseTransfer transfer = await SeedTransferAsync(source.Id, destination.Id, productId: product.Id, quantity: 10m).ConfigureAwait(false);
        Context.ChangeTracker.Clear();

        // Act
        Result<WarehouseTransferDetailDto> result = await _sut.CompleteAsync(transfer.Id, new CompleteTransferRequest(), 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        (await ReadRowsAsync(source.Id).ConfigureAwait(false)).Select(r => r.QuantityOnHand).Should().Equal(4m, 2m, 0m, 0m, -1m);
        (await ReadRowsAsync(destination.Id).ConfigureAwait(false)).Select(r => (r.BatchId, r.QuantityOnHand))
            .Should().BeEquivalentTo(new[] { (sooner.BatchId, 4m), (later.BatchId, 4m), (null, 2m) });
    }

    [Test]
    public async Task CompleteAsync_PlaceTotalBelowQuantity_ReturnsConflictAndBooksNothing()
    {
        // Arrange
        WarehouseEntity source = await SeedWarehouseAsync(code: "SRC-008", name: "Source WH 8").ConfigureAwait(false);
        WarehouseEntity destination = await SeedWarehouseAsync(code: "DST-008", name: "Destination WH 8").ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        StorageLocation shelf = await SeedLocationAsync(source.Id).ConfigureAwait(false);
        await SeedBatchRowAsync(source.Id, await SeedBatchAsync(product.Id, "A").ConfigureAwait(false), 5m).ConfigureAwait(false);
        await SeedBatchRowAsync(source.Id, await SeedBatchAsync(product.Id, "B").ConfigureAwait(false), -2m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, source.Id, shelf.Id, 50m).ConfigureAwait(false);
        WarehouseTransfer transfer = await SeedTransferAsync(source.Id, destination.Id, productId: product.Id, quantity: 4m).ConfigureAwait(false);
        Context.ChangeTracker.Clear();

        // Act
        Result<WarehouseTransferDetailDto> result = await _sut.CompleteAsync(transfer.Id, new CompleteTransferRequest(), 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.ErrorCode.Should().Be("INSUFFICIENT_STOCK");
        result.StatusCode.Should().Be(409);
        Context.ChangeTracker.HasChanges().Should().BeFalse();
        (await ReadRowsAsync(source.Id).ConfigureAwait(false)).Select(r => r.QuantityOnHand).Should().Equal(5m, -2m, 50m);
        (await Context.StockMovements.CountAsync().ConfigureAwait(false)).Should().Be(0);
    }

    [Test]
    public async Task CompleteAsync_SameBatchFromTwoLines_FillsOneDestinationRow()
    {
        // Arrange
        WarehouseEntity source = await SeedWarehouseAsync(code: "SRC-009", name: "Source WH 9").ConfigureAwait(false);
        WarehouseEntity destination = await SeedWarehouseAsync(code: "DST-009", name: "Destination WH 9").ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        Batch batch = await SeedBatchAsync(product.Id).ConfigureAwait(false);
        StorageLocation first = await SeedLocationAsync(source.Id, code: "A-01").ConfigureAwait(false);
        StorageLocation second = await SeedLocationAsync(source.Id, code: "A-02").ConfigureAwait(false);
        await SeedBatchRowAsync(source.Id, batch, 3m, first.Id).ConfigureAwait(false);
        await SeedBatchRowAsync(source.Id, batch, 3m, second.Id).ConfigureAwait(false);
        WarehouseTransfer transfer = await SeedTransferAsync(source.Id, destination.Id).ConfigureAwait(false);
        transfer.Lines.Add(new WarehouseTransferLine { ProductId = product.Id, Quantity = 2m, SourceLocationId = first.Id });
        transfer.Lines.Add(new WarehouseTransferLine { ProductId = product.Id, Quantity = 2m, SourceLocationId = second.Id });
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        Context.ChangeTracker.Clear();

        // Act
        await _sut.CompleteAsync(transfer.Id, new CompleteTransferRequest(), 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        StockLevel row = (await ReadRowsAsync(destination.Id).ConfigureAwait(false)).Should().ContainSingle().Subject;
        (row.BatchId, row.QuantityOnHand).Should().Be((batch.Id, 4m));
    }

    [Test]
    public async Task CompleteAsync_NonDraftTransfer_ReturnsInvalidStatus()
    {
        // Arrange
        WarehouseEntity source = await SeedWarehouseAsync(code: "SRC-004", name: "Source WH 4").ConfigureAwait(false);
        WarehouseEntity destination = await SeedWarehouseAsync(code: "DST-004", name: "Destination WH 4").ConfigureAwait(false);
        WarehouseTransfer transfer = await SeedTransferAsync(source.Id, destination.Id, status: "Completed").ConfigureAwait(false);
        CompleteTransferRequest request = new();

        // Act
        Result<WarehouseTransferDetailDto> result = await _sut.CompleteAsync(transfer.Id, request, 2, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("TRANSFER_NOT_DRAFT");
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task CancelAsync_DraftTransfer_SetsCancelledStatus()
    {
        // Arrange
        WarehouseEntity source = await SeedWarehouseAsync(code: "SRC-005", name: "Source WH 5").ConfigureAwait(false);
        WarehouseEntity destination = await SeedWarehouseAsync(code: "DST-005", name: "Destination WH 5").ConfigureAwait(false);
        WarehouseTransfer transfer = await SeedTransferAsync(source.Id, destination.Id).ConfigureAwait(false);

        // Act
        Result result = await _sut.CancelAsync(transfer.Id, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        WarehouseTransfer? cancelled = await Context.WarehouseTransfers.FindAsync(transfer.Id).ConfigureAwait(false);
        cancelled!.Status.Should().Be("Cancelled");
        cancelled.CompletedAtUtc.Should().BeNull();
        cancelled.CompletedByUserId.Should().BeNull();
    }

    [Test]
    public async Task CancelAsync_NonDraftTransfer_ReturnsInvalidStatus()
    {
        // Arrange
        WarehouseEntity source = await SeedWarehouseAsync(code: "SRC-006", name: "Source WH 6").ConfigureAwait(false);
        WarehouseEntity destination = await SeedWarehouseAsync(code: "DST-006", name: "Destination WH 6").ConfigureAwait(false);
        WarehouseTransfer transfer = await SeedTransferAsync(source.Id, destination.Id, status: "Completed").ConfigureAwait(false);

        // Act
        Result result = await _sut.CancelAsync(transfer.Id, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("TRANSFER_NOT_DRAFT");
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task CancelAsync_NonExistent_ReturnsNotFound()
    {
        // Arrange
        int nonExistentId = 9999;

        // Act
        Result result = await _sut.CancelAsync(nonExistentId, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("TRANSFER_NOT_FOUND");
        result.StatusCode.Should().Be(404);
    }

    /// <summary>
    /// Reads the saved stock rows of a warehouse in the order they were added.
    /// </summary>
    private async Task<List<StockLevel>> ReadRowsAsync(int warehouseId) =>
        await Context.StockLevels.AsNoTracking().Where(s => s.WarehouseId == warehouseId).OrderBy(s => s.Id).ToListAsync().ConfigureAwait(false);
}
