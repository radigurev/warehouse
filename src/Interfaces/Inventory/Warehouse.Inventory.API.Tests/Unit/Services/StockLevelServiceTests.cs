using FluentAssertions;
using Warehouse.Common.Models;
using Warehouse.Inventory.API.Services.Stock;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Requests.Inventory;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Inventory.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for stock level query operations: get, search, and summary.
/// <para>Links to specification SDD-INV-002.</para>
/// </summary>
[TestFixture]
[Category("SDD-INV-002")]
public sealed class StockLevelServiceTests : InventoryTestBase
{
    private StockLevelService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _sut = new StockLevelService(Context, Mapper);
    }

    [Test]
    public async Task GetByIdAsync_ExistingStockLevel_ReturnsStockLevel()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        StockLevel stockLevel = await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 250m).ConfigureAwait(false);

        // Act
        Result<StockLevelDto> result = await _sut.GetByIdAsync(stockLevel.Id, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Id.Should().Be(stockLevel.Id);
    }

    [Test]
    public async Task GetByIdAsync_NonExistent_ReturnsNotFound()
    {
        // Arrange
        int nonExistentId = 9999;

        // Act
        Result<StockLevelDto> result = await _sut.GetByIdAsync(nonExistentId, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("STOCK_LEVEL_NOT_FOUND");
        result.StatusCode.Should().Be(404);
    }

    [Test]
    public async Task GetSummaryByProductAsync_ExistingProduct_ReturnsSummary()
    {
        // Arrange
        WarehouseEntity wh1 = await SeedWarehouseAsync(code: "WH-SUM-1", name: "Warehouse 1").ConfigureAwait(false);
        WarehouseEntity wh2 = await SeedWarehouseAsync(code: "WH-SUM-2", name: "Warehouse 2").ConfigureAwait(false);
        Product product = await SeedProductAsync(code: "SUM-PROD").ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, wh1.Id, quantityOnHand: 100m, quantityReserved: 10m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, wh2.Id, quantityOnHand: 50m, quantityReserved: 5m).ConfigureAwait(false);

        // Act
        Result<StockSummaryDto> result = await _sut.GetSummaryByProductAsync(product.Id, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalOnHand.Should().Be(150m);
        result.Value.TotalReserved.Should().Be(15m);
        result.Value.TotalAvailable.Should().Be(135m);
        result.Value.WarehouseBreakdown.Should().HaveCount(2);
    }

    [Test]
    public async Task GetSummaryByProductAsync_DeletedProduct_ReturnsNotFound()
    {
        // Arrange
        Product product = await SeedProductAsync(isDeleted: true, isActive: false).ConfigureAwait(false);

        // Act
        Result<StockSummaryDto> result = await _sut.GetSummaryByProductAsync(product.Id, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("PRODUCT_NOT_FOUND");
        result.StatusCode.Should().Be(404);
    }

    [Test]
    public async Task SearchAsync_WithWarehouseFilter_ReturnsFilteredResults()
    {
        // Arrange
        WarehouseEntity wh1 = await SeedWarehouseAsync(code: "WH-SRCH-1", name: "WH Search 1").ConfigureAwait(false);
        WarehouseEntity wh2 = await SeedWarehouseAsync(code: "WH-SRCH-2", name: "WH Search 2").ConfigureAwait(false);
        Product product = await SeedProductAsync(code: "SRCH-PROD").ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, wh1.Id, quantityOnHand: 100m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, wh2.Id, quantityOnHand: 200m).ConfigureAwait(false);
        SearchStockLevelsRequest request = new() { WarehouseId = wh1.Id, Page = 1, PageSize = 10 };

        // Act
        Result<PaginatedResponse<StockLevelDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalCount.Should().Be(1);
    }

    /// <summary>CHG-ENH-007 §7.2.1 — warehouse-wide availability sums QuantityOnHand - QuantityReserved across all locations within the warehouse.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task StockLevelService_GetAvailableAsync_SumsAcrossLocationsInWarehouse()
    {
        // Arrange — three locations for the same (warehouse, product); 50-5 + 30-0 + 20-10 = 85.
        WarehouseEntity wh = await SeedWarehouseAsync(code: "WH-AVAIL", name: "Avail WH").ConfigureAwait(false);
        Product product = await SeedProductAsync(code: "AVAIL-PROD").ConfigureAwait(false);
        StorageLocation locA = await SeedLocationAsync(wh.Id, code: "AVAIL-LOC-A").ConfigureAwait(false);
        StorageLocation locB = await SeedLocationAsync(wh.Id, code: "AVAIL-LOC-B").ConfigureAwait(false);
        StorageLocation locC = await SeedLocationAsync(wh.Id, code: "AVAIL-LOC-C").ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, wh.Id, locA.Id, quantityOnHand: 50m, quantityReserved: 5m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, wh.Id, locB.Id, quantityOnHand: 30m, quantityReserved: 0m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, wh.Id, locC.Id, quantityOnHand: 20m, quantityReserved: 10m).ConfigureAwait(false);

        // Act
        Result<StockAvailabilityResponse> result = await _sut
            .GetAvailableAsync(wh.Id, product.Id, CancellationToken.None)
            .ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.WarehouseId.Should().Be(wh.Id);
        result.Value.ProductId.Should().Be(product.Id);
        result.Value.TotalAvailableQuantity.Should().Be(85m);
    }

    /// <summary>CHG-ENH-007 §7.2.1 / §7.1 — when no stock rows exist, the endpoint MUST return 200/zero rather than 404.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task StockLevelService_GetAvailableAsync_Returns200WithZero_WhenNoStockRows()
    {
        // Arrange
        int unknownWarehouseId = 4242;
        int unknownProductId = 9999;

        // Act
        Result<StockAvailabilityResponse> result = await _sut
            .GetAvailableAsync(unknownWarehouseId, unknownProductId, CancellationToken.None)
            .ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.WarehouseId.Should().Be(unknownWarehouseId);
        result.Value.ProductId.Should().Be(unknownProductId);
        result.Value.TotalAvailableQuantity.Should().Be(0m);
    }

    /// <summary>CHG-ENH-007 §7.2.1 — rows for the same product in a different warehouse MUST NOT contribute to the aggregate.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task StockLevelService_GetAvailableAsync_IgnoresOtherWarehouses()
    {
        // Arrange
        WarehouseEntity wh1 = await SeedWarehouseAsync(code: "WH-IGN-1", name: "Avail WH 1").ConfigureAwait(false);
        WarehouseEntity wh2 = await SeedWarehouseAsync(code: "WH-IGN-2", name: "Avail WH 2").ConfigureAwait(false);
        Product product = await SeedProductAsync(code: "IGN-PROD").ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, wh1.Id, quantityOnHand: 40m, quantityReserved: 0m).ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, wh2.Id, quantityOnHand: 500m, quantityReserved: 100m).ConfigureAwait(false);

        // Act
        Result<StockAvailabilityResponse> result = await _sut
            .GetAvailableAsync(wh1.Id, product.Id, CancellationToken.None)
            .ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalAvailableQuantity.Should().Be(40m, "rows in other warehouses MUST NOT contribute.");
    }
}
