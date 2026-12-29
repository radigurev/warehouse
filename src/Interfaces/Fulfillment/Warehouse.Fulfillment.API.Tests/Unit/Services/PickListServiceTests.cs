using MassTransit;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.Enums;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Fulfillment.API.Interfaces;
using Warehouse.Fulfillment.API.Services;
using Warehouse.Fulfillment.API.Tests.Fixtures;
using Warehouse.Fulfillment.DBModel.Models;
using Warehouse.Correlation;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Fulfillment;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Fulfillment;
using Warehouse.ServiceModel.Responses;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.Fulfillment.API.Tests.Unit.Services;

/// <summary>
/// Tests for <see cref="PickListService"/> covering generation, pick confirmation, cancellation, and event publishing.
/// <para>Linked to SDD-FULF-001 section 2.2.</para>
/// </summary>
[TestFixture]
[Category("SDD-FULF-001")]
public sealed class PickListServiceTests : FulfillmentTestBase
{
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private Mock<IFulfillmentEventService> _mockEventService = null!;
    private Mock<IFulfillmentLookupResolver> _mockLookupResolver = null!;
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<IQualityClient> _mockQualityClient = null!;
    private PickListService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();
        _mockEventService = new Mock<IFulfillmentEventService>();
        _mockLookupResolver = new Mock<IFulfillmentLookupResolver>();
        _mockInventoryClient = new Mock<IInventoryClient>();
        _mockQualityClient = new Mock<IQualityClient>();

        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int whId, int pid, CancellationToken _) => Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = whId, ProductId = pid, TotalAvailableQuantity = decimal.MaxValue
            }));

        _mockQualityClient
            .Setup(c => c.GetActiveHoldsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int whId, int pid, CancellationToken _) => Result<ActiveHoldsResponse>.Success(new ActiveHoldsResponse
            {
                WarehouseId = whId,
                ProductId = pid,
                HasActiveHold = false,
                ActiveHoldCount = 0,
                Holds = Array.Empty<ActiveHoldSummary>()
            }));

        _mockLookupResolver
            .Setup(r => r.ResolveWarehouseNameAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);
        _mockLookupResolver
            .Setup(r => r.ResolveWarehouseNamesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, string>());
        _mockLookupResolver
            .Setup(r => r.ResolveProductsAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, (string Code, string Name)>());
        _mockLookupResolver
            .Setup(r => r.ResolveStorageLocationCodesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, string>());

        _sut = new PickListService(Context, Mapper, _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object, _mockEventService.Object, _mockLookupResolver.Object, _mockInventoryClient.Object, _mockQualityClient.Object);
    }

    [Test]
    public async Task GenerateAsync_ConfirmedSO_ReturnsCreatedPickList()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Status, Is.EqualTo(nameof(PickListStatus.Pending)));
            Assert.That(result.Value.Lines, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task GenerateAsync_GeneratesPickListNumber()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.That(result.Value!.PickListNumber, Does.Match(@"PL-\d{8}-\d{4}"));
    }

    [Test]
    public async Task GenerateAsync_TransitionsSOToPicking()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        await Context.Entry(so).ReloadAsync(CancellationToken.None);
        Assert.That(so.Status, Is.EqualTo(nameof(SalesOrderStatus.Picking)));
    }

    [Test]
    public async Task GenerateAsync_PublishesStockReservationRequestedEvent()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationRequestedEvent>(), CancellationToken.None),
            Times.Once);
    }

    [Test]
    public async Task GenerateAsync_DraftSO_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Draft));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("SO_NOT_PICKABLE"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task GenerateAsync_CancelledSO_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Cancelled));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("SO_NOT_PICKABLE"));
        });
    }

    [Test]
    public async Task GenerateAsync_FullyAllocatedSO_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        SalesOrderLine soLine = so.Lines.First();
        await SeedPickListAsync(so.Id, soLine.Id, productId: soLine.ProductId, requestedQuantity: soLine.OrderedQuantity);
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("SO_FULLY_ALLOCATED"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task GenerateAsync_NonExistentSO_ReturnsNotFound()
    {
        // Arrange
        GeneratePickListRequest request = new() { SalesOrderId = 999 };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.That(result.ErrorCode, Is.EqualTo("SO_NOT_FOUND"));
    }

    [TestCase(3.8, true)]
    [TestCase(-0.5, false)]
    public async Task GenerateAsync_PickedLineOnCancelledList_CountsAsAvailable(decimal available, bool expectedSuccess)
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 5m);
        so.Lines.Add(new SalesOrderLine { ProductId = 200, OrderedQuantity = 1m, UnitPrice = 30m, LineTotal = 30m });
        await Context.SaveChangesAsync(CancellationToken.None);
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };
        PickListDetailDto firstList = (await _sut.GenerateAsync(request, 1, CancellationToken.None)).Value!;
        int pickedLineId = firstList.Lines.Single(l => l.ProductId == 100).Id;
        await _sut.ConfirmPickAsync(firstList.Id, pickedLineId, new ConfirmPickRequest { ActualQuantity = 5m }, 1, CancellationToken.None);
        await _sut.CancelAsync(firstList.Id, 1, CancellationToken.None);
        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = so.WarehouseId, ProductId = 100, TotalAvailableQuantity = available
            }));

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.That((result.IsSuccess, result.ErrorCode), Is.EqualTo((expectedSuccess, expectedSuccess ? null : CommonErrorCodes.InsufficientStock)));
    }

    [Test]
    public async Task GenerateAsync_ShortPick_AsksForMissingQuantity()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), orderedQuantity: 2.5m);
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };
        PickListDetailDto firstList = (await _sut.GenerateAsync(request, 1, CancellationToken.None)).Value!;
        await _sut.ConfirmPickAsync(firstList.Id, firstList.Lines.Single().Id, new ConfirmPickRequest { ActualQuantity = 1.05m }, 1, CancellationToken.None);

        // Act
        Result<PickListDetailDto> second = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.That((second.IsSuccess, second.ErrorCode), Is.EqualTo((true, (string?)null)));
        PickListLineDto missingLine = second.Value!.Lines.Single();
        Assert.That(missingLine.RequestedQuantity, Is.EqualTo(1.45m));

        await _sut.ConfirmPickAsync(second.Value.Id, missingLine.Id, new ConfirmPickRequest { ActualQuantity = 1.45m }, 1, CancellationToken.None);
        Result<PickListDetailDto> third = await _sut.GenerateAsync(request, 1, CancellationToken.None);
        Assert.That(third.ErrorCode, Is.EqualTo("SO_FULLY_ALLOCATED"));
    }

    [Test]
    public async Task GenerateAsync_ShortPickOnOpenList_AsksOnlyForMissingQuantity()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 2.5m);
        so.Lines.Add(new SalesOrderLine { ProductId = 200, OrderedQuantity = 1m, UnitPrice = 30m, LineTotal = 30m });
        await Context.SaveChangesAsync(CancellationToken.None);
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };
        PickListDetailDto firstList = (await _sut.GenerateAsync(request, 1, CancellationToken.None)).Value!;
        int pickedLineId = firstList.Lines.Single(l => l.ProductId == 100).Id;
        await _sut.ConfirmPickAsync(firstList.Id, pickedLineId, new ConfirmPickRequest { ActualQuantity = 1.05m }, 1, CancellationToken.None);

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.That((result.IsSuccess, result.ErrorCode), Is.EqualTo((true, (string?)null)));
        PickListLineDto missingLine = result.Value!.Lines.Single();
        Assert.That((missingLine.ProductId, missingLine.RequestedQuantity), Is.EqualTo((100, 1.45m)));
    }

    [Test]
    public async Task ConfirmPickAsync_ValidRequest_SetsLineAsPicked()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m);
        int lineId = pl.Lines.First().Id;
        ConfirmPickRequest request = new() { ActualQuantity = 10m };

        // Act
        Result<PickListLineDto> result = await _sut.ConfirmPickAsync(pl.Id, lineId, request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.ActualPickedQuantity, Is.EqualTo(10m));
            Assert.That(result.Value.Status, Is.EqualTo(nameof(PickListStatus.Completed)));
        });
    }

    [Test]
    public async Task ConfirmPickAsync_AlreadyPicked_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m, status: nameof(PickListStatus.Completed));
        int lineId = pl.Lines.First().Id;
        ConfirmPickRequest request = new() { ActualQuantity = 10m };

        // Act
        Result<PickListLineDto> result = await _sut.ConfirmPickAsync(pl.Id, lineId, request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("LINE_ALREADY_PICKED"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task ConfirmPickAsync_OverPick_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m);
        int lineId = pl.Lines.First().Id;
        ConfirmPickRequest request = new() { ActualQuantity = 15m };

        // Act
        Result<PickListLineDto> result = await _sut.ConfirmPickAsync(pl.Id, lineId, request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("OVER_PICK"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task ConfirmPickAsync_ShortPick_ReleasesExcessReservation()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m);
        int lineId = pl.Lines.First().Id;
        ConfirmPickRequest request = new() { ActualQuantity = 7m };

        // Act
        await _sut.ConfirmPickAsync(pl.Id, lineId, request, 1, CancellationToken.None);

        // Assert
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationReleasedEvent>(), CancellationToken.None),
            Times.Once);
    }

    [Test]
    public async Task ConfirmPickAsync_SaveFails_KeepsReservation()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m);
        ConfirmPickRequest request = new() { ActualQuantity = 7m };
        Context.SavingChanges += (_, _) => throw new DbUpdateException("Connection lost");

        // Act
        Task Act() => _sut.ConfirmPickAsync(pl.Id, pl.Lines.First().Id, request, 1, CancellationToken.None);

        // Assert
        Assert.That(Act, Throws.TypeOf<DbUpdateException>());
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationReleasedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task ConfirmPickAsync_AllLinesPicked_TransitionsPickListToCompleted()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m);
        int lineId = pl.Lines.First().Id;
        ConfirmPickRequest request = new() { ActualQuantity = 10m };

        // Act
        await _sut.ConfirmPickAsync(pl.Id, lineId, request, 1, CancellationToken.None);

        // Assert
        await Context.Entry(pl).ReloadAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(pl.Status, Is.EqualTo(nameof(PickListStatus.Completed)));
            Assert.That(pl.CompletedAtUtc, Is.Not.Null);
        });
    }

    [Test]
    public async Task ConfirmPickAsync_NonExistentPickList_ReturnsNotFound()
    {
        // Arrange
        ConfirmPickRequest request = new() { ActualQuantity = 10m };

        // Act
        Result<PickListLineDto> result = await _sut.ConfirmPickAsync(999, 1, request, 1, CancellationToken.None);

        // Assert
        Assert.That(result.ErrorCode, Is.EqualTo("PICK_LIST_NOT_FOUND"));
    }

    [Test]
    public async Task CancelAsync_PendingPickList_SetsCancelledStatus()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id);

        // Act
        Result<PickListDetailDto> result = await _sut.CancelAsync(pl.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Status, Is.EqualTo(nameof(PickListStatus.Cancelled)));
        });
    }

    [Test]
    public async Task CancelAsync_PendingPickList_ReleasesReservations()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id);

        // Act
        await _sut.CancelAsync(pl.Id, 1, CancellationToken.None);

        // Assert
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationReleasedEvent>(), CancellationToken.None),
            Times.Once);
    }

    [Test]
    public async Task CancelAsync_CompletedPickList_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, status: nameof(PickListStatus.Completed));

        // Act
        Result<PickListDetailDto> result = await _sut.CancelAsync(pl.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("PICK_LIST_ALREADY_COMPLETED"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task GetByIdAsync_ExistingPickList_ReturnsPickListWithLines()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id);

        // Act
        Result<PickListDetailDto> result = await _sut.GetByIdAsync(pl.Id, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Id, Is.EqualTo(pl.Id));
            Assert.That(result.Value.Lines, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task SearchAsync_BySalesOrderId_ReturnsFilteredResults()
    {
        // Arrange
        SalesOrder so1 = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        await SeedPickListAsync(so1.Id, so1.Lines.First().Id);
        SalesOrder so2 = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        await SeedPickListAsync(so2.Id, so2.Lines.First().Id);
        SearchPickListsRequest request = new() { SalesOrderId = so1.Id, Page = 1, PageSize = 10 };

        // Act
        Result<PaginatedResponse<PickListDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        Assert.That(result.Value!.TotalCount, Is.EqualTo(1));
    }

    /// <summary>CHG-ENH-007 V5 / E5 — pick-list generation fails with INSUFFICIENT_STOCK when warehouse-wide availability is below demand for a product. Extensions MUST carry productId, warehouseId, requested, available per PickListService.cs lines 292-298.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task PickListService_Generate_ReturnsInsufficientStock_WhenAvailableBelowDemand()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 10m);
        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = so.WarehouseId, ProductId = 100, TotalAvailableQuantity = 5m
            }));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };
        int pickListCountBefore = await Context.PickLists.CountAsync(CancellationToken.None);

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        int pickListCountAfter = await Context.PickLists.CountAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.InsufficientStock));
            Assert.That(result.StatusCode, Is.EqualTo(409));
            Assert.That(pickListCountAfter, Is.EqualTo(pickListCountBefore), "No PickList MUST be persisted on validation failure.");
            Assert.That(result.Extensions, Is.Not.Null);
            Assert.That(result.Extensions!["productId"], Is.EqualTo(100));
            Assert.That(result.Extensions["warehouseId"], Is.EqualTo(so.WarehouseId));
            Assert.That(result.Extensions["requested"], Is.EqualTo(10m));
            Assert.That(result.Extensions["available"], Is.EqualTo(5m));
        });
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationRequestedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>CHG-ENH-007 B10 / E6 — when IInventoryClient surfaces SERVICE_UNAVAILABLE the pick list generator propagates 503, persists nothing, and does NOT publish a StockReservationRequestedEvent.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task PickListService_GenerateAsync_ReturnsServiceUnavailable_WhenInventoryClient503()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 10m);
        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Failure(
                CommonErrorCodes.ServiceUnavailable,
                "Downstream service Inventory is unavailable. Please retry shortly.",
                503));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };
        int pickListCountBefore = await Context.PickLists.CountAsync(CancellationToken.None);

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        int pickListCountAfter = await Context.PickLists.CountAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
            Assert.That(pickListCountAfter, Is.EqualTo(pickListCountBefore), "No PickList MUST be persisted on downstream failure.");
        });
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationRequestedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>CHG-ENH-007 B14 / B13 — per-product demand aggregation across SO lines: two lines for the same product MUST be summed before the warehouse-wide check.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task PickListService_Generate_AggregatesDemandAcrossLines_BeforeStockCheck()
    {
        // Arrange — seed an SO with two lines for product 100 (qty 6 + 5 = 11) and stub inventory at 10.
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 6m);
        SalesOrderLine secondLine = new()
        {
            SalesOrderId = so.Id, ProductId = 100, OrderedQuantity = 5m, UnitPrice = 25m, LineTotal = 125m,
            PickedQuantity = 0, PackedQuantity = 0, ShippedQuantity = 0
        };
        Context.SalesOrderLines.Add(secondLine);
        await Context.SaveChangesAsync(CancellationToken.None);
        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = so.WarehouseId, ProductId = 100, TotalAvailableQuantity = 10m
            }));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False, "Demand of 11 against available 10 MUST fail INSUFFICIENT_STOCK.");
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.InsufficientStock));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
        _mockInventoryClient.Verify(
            c => c.GetAvailableStockAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()),
            Times.Once,
            "Aggregation MUST issue one availability call per distinct product, not per line.");
    }

    /// <summary>CHG-ENH-007 V5 happy path — when warehouse availability meets demand, the pick list is persisted and exactly one availability call per distinct product is made.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task PickListService_Generate_Succeeds_WhenAvailabilityMeetsDemand()
    {
        // Arrange — SO with two distinct products (100 qty 6, 200 qty 4), both sufficiently stocked.
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 6m);
        SalesOrderLine secondLine = new()
        {
            SalesOrderId = so.Id, ProductId = 200, OrderedQuantity = 4m, UnitPrice = 30m, LineTotal = 120m,
            PickedQuantity = 0, PackedQuantity = 0, ShippedQuantity = 0
        };
        Context.SalesOrderLines.Add(secondLine);
        await Context.SaveChangesAsync(CancellationToken.None);
        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = so.WarehouseId, ProductId = 100, TotalAvailableQuantity = 50m
            }));
        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(so.WarehouseId, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = so.WarehouseId, ProductId = 200, TotalAvailableQuantity = 50m
            }));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Lines, Has.Count.EqualTo(2));
        });
        _mockInventoryClient.Verify(
            c => c.GetAvailableStockAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()),
            Times.Once);
        _mockInventoryClient.Verify(
            c => c.GetAvailableStockAsync(so.WarehouseId, 200, It.IsAny<CancellationToken>()),
            Times.Once);
        _mockInventoryClient.Verify(
            c => c.GetAvailableStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2),
            "Availability MUST be queried once per distinct product, not per line.");
    }

    private static ActiveHoldsResponse BuildActiveHold(
        int warehouseId,
        int productId,
        int activeHoldCount,
        IReadOnlyList<ActiveHoldSummary>? holds = null)
    {
        return new ActiveHoldsResponse
        {
            WarehouseId = warehouseId,
            ProductId = productId,
            HasActiveHold = activeHoldCount > 0,
            ActiveHoldCount = activeHoldCount,
            Holds = holds ?? Array.Empty<ActiveHoldSummary>()
        };
    }

    /// <summary>CHG-FEAT-009 B15 happy path — when no product is on hold the pick list is persisted and the reservation event is published.</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    public async Task PickListService_GenerateAsync_NoProductsOnHold_GeneratesSuccessfully()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B15 (per-distinct-product call) / happy path.
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 10m);
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Lines, Has.Count.EqualTo(1));
        });
        _mockQualityClient.Verify(
            c => c.GetActiveHoldsAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()),
            Times.Once,
            "Hold check MUST be invoked exactly once per distinct product on the happy path.");
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationRequestedEvent>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>CHG-FEAT-009 B19 / E1 — a held product surfaces 409 PRODUCT_ON_QUALITY_HOLD with ProblemDetails extensions populated and NO persistence side effects.</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    public async Task PickListService_GenerateAsync_OneProductOnHold_Returns409WithProductOnQualityHold()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B19 / B20 / E1. SO has two distinct products (100, 200);
        // the second one is on hold — the failure MUST surface that product's ID in extensions.
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 6m);
        SalesOrderLine secondLine = new()
        {
            SalesOrderId = so.Id, ProductId = 200, OrderedQuantity = 4m, UnitPrice = 30m, LineTotal = 120m,
            PickedQuantity = 0, PackedQuantity = 0, ShippedQuantity = 0
        };
        Context.SalesOrderLines.Add(secondLine);
        await Context.SaveChangesAsync(CancellationToken.None);

        ActiveHoldSummary summary = new()
        {
            HoldId = 77,
            BatchId = 201,
            LocationId = null,
            ReasonCode = "Failed inspection",
            PlacedAtUtc = DateTime.UtcNow
        };
        _mockQualityClient
            .Setup(c => c.GetActiveHoldsAsync(so.WarehouseId, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ActiveHoldsResponse>.Success(
                BuildActiveHold(so.WarehouseId, 200, activeHoldCount: 1, holds: new[] { summary })));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };
        int pickListCountBefore = await Context.PickLists.CountAsync(CancellationToken.None);

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        int pickListCountAfter = await Context.PickLists.CountAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(FulfillmentErrorCodes.ProductOnQualityHold));
            Assert.That(result.StatusCode, Is.EqualTo(409));
            Assert.That(pickListCountAfter, Is.EqualTo(pickListCountBefore), "No PickList MUST be persisted on hold failure (B20).");
            Assert.That(result.Extensions, Is.Not.Null);
            Assert.That(result.Extensions!["productId"], Is.EqualTo(200));
            Assert.That(result.Extensions["warehouseId"], Is.EqualTo(so.WarehouseId));
            Assert.That(result.Extensions["activeHoldCount"], Is.EqualTo(1));
            Assert.That(result.Extensions["holdIds"], Is.EqualTo(new[] { 77 }));
        });
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationRequestedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never,
            "No StockReservationRequestedEvent MUST be published when the hold check fails (B20).");
    }

    /// <summary>CHG-FEAT-009 B17 — first product hit short-circuits the loop; subsequent products MUST NOT be queried.</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    public async Task PickListService_GenerateAsync_FirstProductOnHold_ShortCircuits()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B17 / B27 (short-circuit on first hit).
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 6m);
        SalesOrderLine secondLine = new()
        {
            SalesOrderId = so.Id, ProductId = 200, OrderedQuantity = 4m, UnitPrice = 30m, LineTotal = 120m,
            PickedQuantity = 0, PackedQuantity = 0, ShippedQuantity = 0
        };
        Context.SalesOrderLines.Add(secondLine);
        await Context.SaveChangesAsync(CancellationToken.None);

        ActiveHoldSummary summary = new()
        {
            HoldId = 99, BatchId = null, LocationId = null,
            ReasonCode = "Hold", PlacedAtUtc = DateTime.UtcNow
        };
        _mockQualityClient
            .Setup(c => c.GetActiveHoldsAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ActiveHoldsResponse>.Success(
                BuildActiveHold(so.WarehouseId, 100, activeHoldCount: 1, holds: new[] { summary })));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(FulfillmentErrorCodes.ProductOnQualityHold));
        });
        _mockQualityClient.Verify(
            c => c.GetActiveHoldsAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()),
            Times.Once,
            "Hold check MUST be invoked for the first product.");
        _mockQualityClient.Verify(
            c => c.GetActiveHoldsAsync(so.WarehouseId, 200, It.IsAny<CancellationToken>()),
            Times.Never,
            "After first hit the loop MUST short-circuit — subsequent products MUST NOT be queried (B17).");
    }

    /// <summary>CHG-FEAT-009 B26 — duplicate product lines collapse to one hold-check call per distinct ProductId.</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    public async Task PickListService_GenerateAsync_DuplicateProductLines_DeduplicatesClientCalls()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B26 (per-distinct-product de-duplication).
        // SO with three lines all referencing product 100 → exactly one hold-check call expected.
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 4m);
        SalesOrderLine secondLine = new()
        {
            SalesOrderId = so.Id, ProductId = 100, OrderedQuantity = 3m, UnitPrice = 25m, LineTotal = 75m,
            PickedQuantity = 0, PackedQuantity = 0, ShippedQuantity = 0
        };
        SalesOrderLine thirdLine = new()
        {
            SalesOrderId = so.Id, ProductId = 100, OrderedQuantity = 2m, UnitPrice = 25m, LineTotal = 50m,
            PickedQuantity = 0, PackedQuantity = 0, ShippedQuantity = 0
        };
        Context.SalesOrderLines.Add(secondLine);
        Context.SalesOrderLines.Add(thirdLine);
        await Context.SaveChangesAsync(CancellationToken.None);
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.That(result.IsSuccess, Is.True);
        _mockQualityClient.Verify(
            c => c.GetActiveHoldsAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()),
            Times.Once,
            "Hold check MUST be invoked exactly once per distinct product, regardless of duplicate lines (B26).");
        _mockQualityClient.Verify(
            c => c.GetActiveHoldsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>CHG-FEAT-009 B16 — hold check runs AFTER stock check. If stock check already failed, the more specific PRODUCT_ON_QUALITY_HOLD MUST NOT mask the broader INSUFFICIENT_STOCK gate.</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    public async Task PickListService_GenerateAsync_HoldCheckAfterStockCheck()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B16 (ordering rule).
        // Insufficient stock AND a hold for the same product → caller MUST see INSUFFICIENT_STOCK.
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 10m);
        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = so.WarehouseId, ProductId = 100, TotalAvailableQuantity = 5m
            }));
        ActiveHoldSummary summary = new()
        {
            HoldId = 1, BatchId = null, LocationId = null,
            ReasonCode = "Hold", PlacedAtUtc = DateTime.UtcNow
        };
        _mockQualityClient
            .Setup(c => c.GetActiveHoldsAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ActiveHoldsResponse>.Success(
                BuildActiveHold(so.WarehouseId, 100, activeHoldCount: 1, holds: new[] { summary })));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.InsufficientStock),
                "Stock gate runs first — INSUFFICIENT_STOCK MUST surface even when the same product also has a hold (B16).");
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
        _mockQualityClient.Verify(
            c => c.GetActiveHoldsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never,
            "Hold check MUST NOT run after the stock-availability gate has already failed (B16 / OQ-Q2).");
    }

    /// <summary>CHG-FEAT-009 B18 / E2 — IQualityClient SERVICE_UNAVAILABLE propagates unchanged; no pick list is persisted, no event is published (fail-closed).</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    public async Task PickListService_GenerateAsync_QualityClientReturnsServiceUnavailable_PropagatesFailure()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B18 / B28 / E2 (fail-closed posture).
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 10m);
        _mockQualityClient
            .Setup(c => c.GetActiveHoldsAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ActiveHoldsResponse>.Failure(
                CommonErrorCodes.ServiceUnavailable,
                "Downstream service Quality is unavailable. Please retry shortly.",
                503));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };
        int pickListCountBefore = await Context.PickLists.CountAsync(CancellationToken.None);

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        int pickListCountAfter = await Context.PickLists.CountAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
            Assert.That(pickListCountAfter, Is.EqualTo(pickListCountBefore), "No PickList MUST be persisted when hold check is undetermined (B18).");
        });
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationRequestedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>CHG-FEAT-009 B24 / B29 — circuit-open surfaces as SERVICE_UNAVAILABLE via Result.Failure and propagates with no side effects.</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    public async Task PickListService_GenerateAsync_QualityClientCircuitOpen_PropagatesFailure()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B24 / B29. The client surfaces BrokenCircuit as
        // SERVICE_UNAVAILABLE — the service-level behavior MUST be identical to B18.
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 10m);
        _mockQualityClient
            .Setup(c => c.GetActiveHoldsAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ActiveHoldsResponse>.Failure(
                CommonErrorCodes.ServiceUnavailable,
                "Downstream service Quality is unavailable. Please retry shortly.",
                503));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        Result<PickListDetailDto> result = await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
        });
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<StockReservationRequestedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>CHG-FEAT-009 B20 — when the hold check fails, no PickList / PickListLine row is persisted (SaveChangesAsync never reaches the PickList insert).</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    public async Task PickListService_GenerateAsync_NoPersistenceOnHoldFailure()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B20 (non-mutating failure path).
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Confirmed), productId: 100, orderedQuantity: 10m);
        ActiveHoldSummary summary = new()
        {
            HoldId = 5, BatchId = null, LocationId = null,
            ReasonCode = "Hold", PlacedAtUtc = DateTime.UtcNow
        };
        _mockQualityClient
            .Setup(c => c.GetActiveHoldsAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ActiveHoldsResponse>.Success(
                BuildActiveHold(so.WarehouseId, 100, activeHoldCount: 1, holds: new[] { summary })));
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        int pickListCount = await Context.PickLists.CountAsync(CancellationToken.None);
        int pickListLineCount = await Context.PickListLines.CountAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(pickListCount, Is.EqualTo(0), "No PickList row MUST be persisted on hold failure (B20).");
            Assert.That(pickListLineCount, Is.EqualTo(0), "No PickListLine row MUST be persisted on hold failure (B20).");
        });
        // Also verify the SO status did NOT transition to Picking.
        await Context.Entry(so).ReloadAsync(CancellationToken.None);
        Assert.That(so.Status, Is.EqualTo(nameof(SalesOrderStatus.Confirmed)),
            "SO status MUST NOT transition to Picking when the hold gate fails (B20).");
    }

    /// <summary>CHG-FEAT-009 B21 — hold check applies to both Confirmed AND Picking SO statuses.</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    public async Task PickListService_GenerateAsync_PicikingStatusSo_StillSubjectToHoldCheck()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B21 (Picking-state SOs still subject to the gate).
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking), productId: 100, orderedQuantity: 10m);
        GeneratePickListRequest request = new() { SalesOrderId = so.Id };

        // Act
        await _sut.GenerateAsync(request, 1, CancellationToken.None);

        // Assert
        _mockQualityClient.Verify(
            c => c.GetActiveHoldsAsync(so.WarehouseId, 100, It.IsAny<CancellationToken>()),
            Times.Once,
            "Hold check MUST run for Picking-status SOs as well as Confirmed (B21).");
    }

    /// <summary>CHG-FEAT-009 B32 — a hold returned by Quality.API with a null WarehouseId on the summary blocks any warehouse. Deferred: see Ignore reason.</summary>
    [Test]
    [Category("CHG-FEAT-009")]
    [Ignore("Reason: QualityHold.WarehouseId is currently non-nullable; global holds cannot be expressed in v1 of the data model. Re-enable when the column becomes nullable in a follow-up CHG.")]
    public async Task PickListService_GenerateAsync_GlobalHold_BlocksAnyWarehouse()
    {
        // Arrange — Covers CHG-FEAT-009 §2.3 B32 (global hold).
        await Task.CompletedTask;
    }
}
