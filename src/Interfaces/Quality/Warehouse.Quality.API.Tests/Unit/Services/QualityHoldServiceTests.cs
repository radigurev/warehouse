using FluentAssertions;
using MassTransit;
using Moq;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.API.Services;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.Quality.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for <see cref="QualityHoldService"/>. Covers SDD-QUAL-001 §2.4 (Quality Holds).
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class QualityHoldServiceTests : QualityTestBase
{
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<IQualityEventService> _mockEventService = null!;
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private QualityHoldService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockInventoryClient = new Mock<IInventoryClient>(MockBehavior.Loose);
        _mockEventService = new Mock<IQualityEventService>();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();

        ConfigureDefaultInventory();
        _sut = new QualityHoldService(
            Context, Mapper, _mockInventoryClient.Object, _mockEventService.Object,
            _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object);
    }

    private void ConfigureDefaultInventory()
    {
        _mockInventoryClient
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<WarehouseDetailDto>.Success(new WarehouseDetailDto
                {
                    Id = id, Code = $"WH-{id}", Name = "WH", IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow, Zones = Array.Empty<ZoneDto>()
                }));
        _mockInventoryClient
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<ProductDetailDto>.Success(new ProductDetailDto
                {
                    Id = id, Code = $"P-{id}", Name = "P", UnitOfMeasureId = 1, UnitOfMeasureName = "EA",
                    RequiresBatchTracking = true, IsActive = true, CreatedAtUtc = DateTime.UtcNow
                }));
        _mockInventoryClient
            .Setup(c => c.GetLocationByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<StorageLocationDto>.Success(new StorageLocationDto
                {
                    Id = id, Code = $"L-{id}", Name = "L", WarehouseId = 1, WarehouseName = "WH",
                    LocationType = "Bin", CreatedAtUtc = DateTime.UtcNow
                }));
        _mockInventoryClient
            .Setup(c => c.GetBatchByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<BatchDto>.Success(new BatchDto
                {
                    Id = id, BatchNumber = $"B-{id}", ProductId = 101, ProductName = "P",
                    IsActive = true, CreatedAtUtc = DateTime.UtcNow
                }));
    }

    private static PlaceQualityHoldRequest BuildPlaceRequest(
        int productId = 101, int batchId = 201, int warehouseId = 1, int? locationId = null,
        string reason = "Routine failed")
    {
        return new PlaceQualityHoldRequest
        {
            ProductId = productId,
            BatchId = batchId,
            WarehouseId = warehouseId,
            LocationId = locationId,
            Reason = reason
        };
    }

    [Test]
    public async Task Place_ValidRequest_PersistsHoldAndPublishesQualityHoldPlacedEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1.

        // Act
        Result<QualityHoldDto> result = await _sut.PlaceAsync(BuildPlaceRequest(), userId: 4, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Status.Should().Be(QualityHoldStatus.Active);
        }
        _mockPublishEndpoint.Verify(p => p.Publish(
            It.Is<QualityHoldPlacedEvent>(e =>
                e.QualityHoldId == result.Value.Id && e.ProductId == 101 && e.BatchId == 201 && e.WarehouseId == 1 &&
                e.Reason == "Routine failed" && e.PlacedByUserId == 4),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Place_DuplicateActiveHoldSameTuple_ReturnsDuplicateActiveHold()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 / V40.
        await _sut.PlaceAsync(BuildPlaceRequest(), userId: 1, CancellationToken.None);

        // Act
        Result<QualityHoldDto> result = await _sut.PlaceAsync(BuildPlaceRequest(), userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.DuplicateActiveHold);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task Place_DuplicateActiveHoldWithDifferentLocation_Succeeds()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 (LocationId is part of tuple).
        await _sut.PlaceAsync(BuildPlaceRequest(locationId: 1), userId: 1, CancellationToken.None);

        // Act
        Result<QualityHoldDto> result = await _sut.PlaceAsync(BuildPlaceRequest(locationId: 2), userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Test]
    public async Task Place_InvalidBatch_ReturnsInvalidBatch()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 / V34 (resolved via IInventoryClient.GetBatchByIdAsync OQ-1 follow-up).
        _mockInventoryClient
            .Setup(c => c.GetBatchByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<BatchDto>.Failure(QualityErrorCodes.InvalidBatch, "Batch not found", 400));

        // Act
        Result<QualityHoldDto> result = await _sut.PlaceAsync(BuildPlaceRequest(), userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InvalidBatch);
            result.StatusCode.Should().Be(400);
        }
    }

    [Test]
    public async Task Place_BatchBelongsToDifferentProduct_ReturnsInvalidBatch()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 / V34 (batch must belong to product).
        _mockInventoryClient
            .Setup(c => c.GetBatchByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<BatchDto>.Success(new BatchDto
                {
                    Id = id, BatchNumber = $"B-{id}", ProductId = 999, ProductName = "Different",
                    IsActive = true, CreatedAtUtc = DateTime.UtcNow
                }));

        // Act
        Result<QualityHoldDto> result = await _sut.PlaceAsync(BuildPlaceRequest(productId: 101), userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InvalidBatch);
        }
    }

    [Test]
    public async Task Place_InvalidWarehouse_ReturnsInvalidWarehouse()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 / V35.
        _mockInventoryClient
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<WarehouseDetailDto>.Failure(QualityErrorCodes.InvalidWarehouse, "Not found", 400));

        // Act
        Result<QualityHoldDto> result = await _sut.PlaceAsync(BuildPlaceRequest(warehouseId: 99999), userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidWarehouse);
    }

    [Test]
    public async Task Place_LocationFromDifferentWarehouse_ReturnsInvalidLocation()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 / V36 (resolved by CHG-ENH-008 follow-up).
        _mockInventoryClient
            .Setup(c => c.GetLocationByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<StorageLocationDto>.Success(new StorageLocationDto
                {
                    Id = id,
                    Code = $"L-{id}",
                    Name = $"Loc {id}",
                    WarehouseId = 9999,
                    WarehouseName = "Other WH",
                    LocationType = "Bin",
                    CreatedAtUtc = DateTime.UtcNow
                }));

        // Act
        Result<QualityHoldDto> result = await _sut.PlaceAsync(
            BuildPlaceRequest(warehouseId: 1, locationId: 77), userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InvalidLocation);
            result.StatusCode.Should().Be(400);
        }
    }

    [Test]
    public async Task Place_PublishesQualityHoldPlacedEvent_WithCorrelationId()
    {
        // Arrange — Covers SDD-QUAL-001 §2.7.4 (correlation on publish).
        _mockCorrelationIdAccessor.SetupGet(a => a.CorrelationId).Returns("corr-1");

        // Act
        await _sut.PlaceAsync(BuildPlaceRequest(), userId: 9, CancellationToken.None);

        // Assert
        _mockPublishEndpoint.Verify(p => p.Publish(
            It.Is<QualityHoldPlacedEvent>(e => e.PlacedByUserId == 9 && e.CorrelationId == "corr-1"),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Release_ActiveHold_TransitionsToReleased_AndPublishesQualityHoldReleasedEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.2.
        QualityHold hold = await SeedQualityHoldAsync(status: QualityHoldStatus.Active);
        ReleaseQualityHoldRequest request = new() { ReleaseReason = "Re-inspection passed" };

        // Act
        Result<QualityHoldDto> result = await _sut.ReleaseAsync(hold.Id, request, userId: 2, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Status.Should().Be(QualityHoldStatus.Released);
        }
        _mockPublishEndpoint.Verify(p => p.Publish(
            It.Is<QualityHoldReleasedEvent>(e =>
                e.QualityHoldId == hold.Id && e.ProductId == hold.ProductId && e.BatchId == hold.BatchId &&
                e.PlacedByUserId == 1 && e.ReleasedByUserId == 2 && e.ReleaseReason == "Re-inspection passed"),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Release_AlreadyReleased_ReturnsInvalidHoldStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.2 / V51.
        QualityHold hold = await SeedQualityHoldAsync(status: QualityHoldStatus.Released);
        ReleaseQualityHoldRequest request = new();

        // Act
        Result<QualityHoldDto> result = await _sut.ReleaseAsync(hold.Id, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InvalidHoldStatusTransition);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task Release_NonExistent_ReturnsHoldNotFound()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.3 / E22.
        ReleaseQualityHoldRequest request = new();

        // Act
        Result<QualityHoldDto> result = await _sut.ReleaseAsync(99999, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.HoldNotFound);
            result.StatusCode.Should().Be(404);
        }
    }

    [Test]
    public async Task Release_PublishesQualityHoldReleasedEvent_WithCorrelationId()
    {
        // Arrange — Covers SDD-QUAL-001 §2.7.4 (correlation on publish).
        _mockCorrelationIdAccessor.SetupGet(a => a.CorrelationId).Returns("corr-1");
        QualityHold hold = await SeedQualityHoldAsync(status: QualityHoldStatus.Active);

        // Act
        await _sut.ReleaseAsync(hold.Id, new ReleaseQualityHoldRequest(), userId: 5, CancellationToken.None);

        // Assert
        _mockPublishEndpoint.Verify(p => p.Publish(
            It.Is<QualityHoldReleasedEvent>(e => e.ReleasedByUserId == 5 && e.CorrelationId == "corr-1"),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Search_FilterByStatusAndProduct_ReturnsMatchingHolds()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.3 (filter by status/product).
        await SeedQualityHoldAsync(productId: 100, status: QualityHoldStatus.Active);
        await SeedQualityHoldAsync(productId: 200, status: QualityHoldStatus.Active);
        await SeedQualityHoldAsync(productId: 100, status: QualityHoldStatus.Released);
        SearchQualityHoldsRequest request = new()
        {
            ProductId = 100,
            Status = QualityHoldStatus.Active
        };

        // Act
        Result<PaginatedResponse<QualityHoldDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Items.Should().HaveCount(1);
            result.Value.Items[0].ProductId.Should().Be(100);
            result.Value.Items[0].Status.Should().Be(QualityHoldStatus.Active);
        }
    }

    [Test]
    public async Task Search_DefaultSort_SortsByPlacedAtDescending()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.3 (default sort).
        QualityHold older = await SeedQualityHoldAsync(productId: 100, batchId: 101);
        older.PlacedAtUtc = DateTime.UtcNow.AddDays(-2);
        QualityHold newer = await SeedQualityHoldAsync(productId: 200, batchId: 201);
        newer.PlacedAtUtc = DateTime.UtcNow;
        await Context.SaveChangesAsync(CancellationToken.None);

        // Act
        Result<PaginatedResponse<QualityHoldDto>> result = await _sut.SearchAsync(new SearchQualityHoldsRequest(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Select(i => i.Id).Should().ContainInOrder(newer.Id, older.Id);
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldService_GetActiveHoldsAsync_NoActiveHolds_ReturnsEmpty200()
    {
        // Arrange — Covers CHG-FEAT-009 §2.1 / B3.
        // No QualityHold rows seeded for (warehouseId=1, productId=101).

        // Act
        Result<ActiveHoldsResponse> result = await _sut.GetActiveHoldsAsync(
            warehouseId: 1, productId: 101, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.WarehouseId.Should().Be(1);
            result.Value.ProductId.Should().Be(101);
            result.Value.HasActiveHold.Should().BeFalse();
            result.Value.ActiveHoldCount.Should().Be(0);
            result.Value.Holds.Should().BeEmpty();
        }
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldService_GetActiveHoldsAsync_OneActiveHold_ReturnsTrueWithSummary()
    {
        // Arrange — Covers CHG-FEAT-009 §2.1 / B4 / B5.
        QualityHold seeded = await SeedQualityHoldAsync(
            productId: 101, batchId: 201, warehouseId: 1, status: QualityHoldStatus.Active);

        // Act
        Result<ActiveHoldsResponse> result = await _sut.GetActiveHoldsAsync(
            warehouseId: 1, productId: 101, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.HasActiveHold.Should().BeTrue();
            result.Value.ActiveHoldCount.Should().Be(1);
            result.Value.Holds.Should().HaveCount(1);
            ActiveHoldSummary summary = result.Value.Holds[0];
            summary.HoldId.Should().Be(seeded.Id);
            summary.BatchId.Should().Be(201);
            summary.ReasonCode.Should().Be(seeded.Reason);
            summary.PlacedAtUtc.Should().Be(seeded.PlacedAtUtc);
        }
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldService_GetActiveHoldsAsync_ReleasedHold_NotReturned()
    {
        // Arrange — Covers CHG-FEAT-009 §2.1 / B4 (Status='Active' only).
        await SeedQualityHoldAsync(
            productId: 101, batchId: 201, warehouseId: 1, status: QualityHoldStatus.Released);

        // Act
        Result<ActiveHoldsResponse> result = await _sut.GetActiveHoldsAsync(
            warehouseId: 1, productId: 101, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.HasActiveHold.Should().BeFalse();
            result.Value.ActiveHoldCount.Should().Be(0);
            result.Value.Holds.Should().BeEmpty();
        }
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldService_GetActiveHoldsAsync_DifferentWarehouse_NotReturned()
    {
        // Arrange — Covers CHG-FEAT-009 §2.1 / B4 (warehouse-scoped match).
        await SeedQualityHoldAsync(
            productId: 101, batchId: 201, warehouseId: 2, status: QualityHoldStatus.Active);

        // Act
        Result<ActiveHoldsResponse> result = await _sut.GetActiveHoldsAsync(
            warehouseId: 1, productId: 101, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.HasActiveHold.Should().BeFalse();
            result.Value.ActiveHoldCount.Should().Be(0);
        }
    }

    [Test]
    [Category("CHG-FEAT-009")]
    [Ignore("Reason: QualityHold.WarehouseId is currently non-nullable; global holds cannot be expressed in v1 of the data model. Re-enable when the column becomes nullable in a follow-up CHG.")]
    public async Task QualityHoldService_GetActiveHoldsAsync_GlobalHold_ReturnedForAnyWarehouse()
    {
        // Arrange — Covers CHG-FEAT-009 §2.1 / B4 / B32 (global hold semantics).
        await Task.CompletedTask;
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldService_GetActiveHoldsAsync_IgnoresBatchAndLocationFilters()
    {
        // Arrange — Covers CHG-FEAT-009 §2.1 / B4 (BatchId and LocationId ignored for v1 match).
        await SeedQualityHoldAsync(
            productId: 101, batchId: 201, warehouseId: 1, locationId: null, status: QualityHoldStatus.Active);
        await SeedQualityHoldAsync(
            productId: 101, batchId: 202, warehouseId: 1, locationId: 5, status: QualityHoldStatus.Active);

        // Act
        Result<ActiveHoldsResponse> result = await _sut.GetActiveHoldsAsync(
            warehouseId: 1, productId: 101, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.HasActiveHold.Should().BeTrue();
            result.Value.ActiveHoldCount.Should().Be(2);
            result.Value.Holds.Should().HaveCount(2);
            result.Value.Holds.Select(h => h.BatchId).Should().Contain(new int?[] { 201, 202 });
        }
    }
}
