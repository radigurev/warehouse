using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Production.API.Constants;
using Warehouse.Production.API.Interfaces;
using Warehouse.Production.API.Services;
using Warehouse.Production.API.Tests.Fixtures;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for the production order service: CRUD, line management, full status machine.
/// <para>Links to specification SDD-PROD-001 §2.1.</para>
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class ProductionOrderServiceTests : ProductionTestBase
{
    private const int ParentProductId = 100;
    private const int BomId = 200;
    private const int WarehouseId = 1;

    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<ISequenceGenerator> _mockSequenceGenerator = null!;
    private Mock<IProductionEventService> _mockEventService = null!;
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private ProductionOrderService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockInventoryClient = new Mock<IInventoryClient>();
        _mockSequenceGenerator = new Mock<ISequenceGenerator>();
        _mockEventService = new Mock<IProductionEventService>();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();

        ConfigureProductMock(active: true);
        ConfigureBomMock();
        ConfigureWarehouseMock();
        _mockSequenceGenerator
            .Setup(s => s.NextAsync("MO", It.IsAny<CancellationToken>()))
            .ReturnsAsync($"MO-{DateTime.UtcNow:yyyyMMdd}-0001");

        _sut = new ProductionOrderService(
            Context, Mapper,
            _mockInventoryClient.Object,
            _mockSequenceGenerator.Object,
            _mockEventService.Object,
            _mockPublishEndpoint.Object,
            _mockCorrelationIdAccessor.Object);
    }

    [Test]
    public async Task Create_ValidRequest_ReturnsCreatedOrder()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        CreateProductionOrderRequest request = BuildCreateRequest(wc.Id, plannedOutputQuantity: 10m);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(ProductionOrderStatus.Draft);
        result.Value.MoNumber.Should().StartWith("MO-");
        result.Value.Lines.Should().HaveCount(3);
    }

    [Test]
    public async Task Create_BomNotFound_ReturnsBomNotFoundError()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        _mockInventoryClient
            .Setup(c => c.GetBomByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<BomDetailDto>.Failure(InventoryErrorCodes.BomNotFound, "Not found.", 404));
        CreateProductionOrderRequest request = BuildCreateRequest(wc.Id);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(InventoryErrorCodes.BomNotFound);
        result.StatusCode.Should().Be(404);
    }

    [Test]
    public async Task Create_ServiceUnavailable_PropagatesServiceUnavailable()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        _mockInventoryClient
            .Setup(c => c.GetBomByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<BomDetailDto>.Failure(CommonErrorCodes.ServiceUnavailable, "Down.", 503));
        CreateProductionOrderRequest request = BuildCreateRequest(wc.Id);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(CommonErrorCodes.ServiceUnavailable);
        result.StatusCode.Should().Be(503);
    }

    [Test]
    public async Task Create_InvalidWarehouse_ReturnsInvalidWarehouse()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        _mockInventoryClient
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<WarehouseDetailDto>.Failure(InventoryErrorCodes.InvalidWarehouse, "WH missing", 400));
        CreateProductionOrderRequest request = BuildCreateRequest(wc.Id);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(InventoryErrorCodes.InvalidWarehouse);
    }

    [Test]
    public async Task Create_AutoPopulatesLinesFromBom_ScaledByPlannedOutputQuantity()
    {
        // Arrange — stub BOM has 2 lines (101 qty=2, 102 qty=3); PlannedOutputQuantity = 10
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        CreateProductionOrderRequest request = BuildCreateRequest(wc.Id, plannedOutputQuantity: 10m);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        IReadOnlyList<ProductionOrderLineDto> lines = result.Value!.Lines;
        lines.Should().HaveCount(3);
        ProductionOrderLineDto inputA = lines.First(l => l.LineKind == ProductionOrderLineKind.Input && l.ProductId == 101);
        ProductionOrderLineDto inputB = lines.First(l => l.LineKind == ProductionOrderLineKind.Input && l.ProductId == 102);
        ProductionOrderLineDto outputLine = lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        Assert.Multiple(() =>
        {
            Assert.That(inputA.PlannedQuantity, Is.EqualTo(20m));
            Assert.That(inputB.PlannedQuantity, Is.EqualTo(30m));
            Assert.That(outputLine.PlannedQuantity, Is.EqualTo(10m));
            Assert.That(outputLine.ProductId, Is.EqualTo(ParentProductId));
        });
    }

    [Test]
    public async Task Release_DraftWithInputAndOutput_TransitionsToReleased()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Draft).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.ReleaseAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(ProductionOrderStatus.Released);
        result.Value.ReleasedAtUtc.Should().NotBeNull();
    }

    [Test]
    public async Task Start_Released_TransitionsToInProgress()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Released).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.StartAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(ProductionOrderStatus.InProgress);
        result.Value.StartedAtUtc.Should().NotBeNull();
    }

    [Test]
    public async Task Complete_InProgress_TransitionsToCompleted_AndPublishesCompletedEvent()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.InProgress).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CompleteAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(ProductionOrderStatus.Completed);
        _mockPublishEndpoint.Verify(
            p => p.Publish(
                It.Is<ProductionOrderCompletedEvent>(e =>
                    e.ProductionOrderId == order.Id && e.ProductionOrderNumber == order.MoNumber &&
                    e.ParentProductId == order.ParentProductId && e.PlannedOutputQuantity == 10m && e.ActualOutputQuantity == 0m &&
                    e.CompletedByUserId == 1 && e.CompletedAtUtc == order.CompletedAtUtc),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Close_Completed_TransitionsToClosed()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Completed).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CloseAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(ProductionOrderStatus.Closed);
        result.Value.ClosedAtUtc.Should().NotBeNull();
    }

    [Test]
    public async Task Cancel_Draft_TransitionsToCancelled()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Draft).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CancelAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(ProductionOrderStatus.Cancelled);
        result.Value.CancelledAtUtc.Should().NotBeNull();
    }

    [Test]
    public async Task Cancel_Released_TransitionsToCancelled()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Released).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CancelAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(ProductionOrderStatus.Cancelled);
    }

    [TestCase(ProductionOrderStatus.Released)]
    [TestCase(ProductionOrderStatus.InProgress)]
    [TestCase(ProductionOrderStatus.Completed)]
    [TestCase(ProductionOrderStatus.Closed)]
    [TestCase(ProductionOrderStatus.Cancelled)]
    public async Task Release_FromNonDraft_ReturnsInvalidMoStatusTransition(string status)
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: status).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.ReleaseAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidMoStatusTransition);
        result.StatusCode.Should().Be(409);
    }

    [TestCase(ProductionOrderStatus.Draft)]
    [TestCase(ProductionOrderStatus.InProgress)]
    [TestCase(ProductionOrderStatus.Completed)]
    [TestCase(ProductionOrderStatus.Closed)]
    [TestCase(ProductionOrderStatus.Cancelled)]
    public async Task Start_FromNonReleased_ReturnsInvalidMoStatusTransition(string status)
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: status).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.StartAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidMoStatusTransition);
    }

    [TestCase(ProductionOrderStatus.Draft)]
    [TestCase(ProductionOrderStatus.Released)]
    [TestCase(ProductionOrderStatus.Completed)]
    [TestCase(ProductionOrderStatus.Closed)]
    [TestCase(ProductionOrderStatus.Cancelled)]
    public async Task Complete_FromNonInProgress_ReturnsInvalidMoStatusTransition(string status)
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: status).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CompleteAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidMoStatusTransition);
    }

    [TestCase(ProductionOrderStatus.Draft)]
    [TestCase(ProductionOrderStatus.Released)]
    [TestCase(ProductionOrderStatus.InProgress)]
    [TestCase(ProductionOrderStatus.Closed)]
    [TestCase(ProductionOrderStatus.Cancelled)]
    public async Task Close_FromNonCompleted_ReturnsInvalidMoStatusTransition(string status)
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: status).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CloseAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidMoStatusTransition);
    }

    [TestCase(ProductionOrderStatus.InProgress)]
    [TestCase(ProductionOrderStatus.Completed)]
    [TestCase(ProductionOrderStatus.Closed)]
    [TestCase(ProductionOrderStatus.Cancelled)]
    public async Task Cancel_FromNonDraftOrReleased_ReturnsInvalidMoStatusTransition(string status)
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: status).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CancelAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidMoStatusTransition);
    }

    [Test]
    public async Task Release_RequiresAtLeastOneInputLine()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(
            wc.Id, status: ProductionOrderStatus.Draft, includeInputLine: false, includeOutputLine: true).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.ReleaseAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.MoMustHaveInputLines);
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task Release_RequiresExactlyOneOutputLine()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(
            wc.Id, status: ProductionOrderStatus.Draft, includeInputLine: true, includeOutputLine: false).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.ReleaseAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.MoMustHaveOutputLines);
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task Cancel_RejectsWhenConsumptionExists()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Released).ConfigureAwait(false);
        ProductionOrderLine inputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Input);
        await SeedMaterialConsumptionAsync(order.Id, inputLine.Id, inputLine.ProductId).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CancelAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidMoStatusTransition);
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task Cancel_RejectsWhenOutputExists()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Released).ConfigureAwait(false);
        ProductionOrderLine outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        await SeedProductionOutputAsync(order.Id, outputLine.Id, outputLine.ProductId).ConfigureAwait(false);

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.CancelAsync(order.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidMoStatusTransition);
    }

    [Test]
    public async Task UpdateHeader_DraftOrder_RecalculatesLineQuantities()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Draft, plannedOutputQuantity: 10m, inputPlannedQuantity: 20m).ConfigureAwait(false);
        UpdateProductionOrderHeaderRequest request = new()
        {
            PlannedOutputQuantity = 20m,
            WorkCenterId = wc.Id,
            DestinationWarehouseId = WarehouseId
        };

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.UpdateHeaderAsync(order.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.PlannedOutputQuantity.Should().Be(20m);
        ProductionOrderLineDto inputLine = result.Value.Lines.First(l => l.LineKind == ProductionOrderLineKind.Input);
        inputLine.PlannedQuantity.Should().Be(40m);
    }

    [Test]
    public async Task UpdateHeader_NonDraftOrder_ReturnsMoNotEditable()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Released).ConfigureAwait(false);
        UpdateProductionOrderHeaderRequest request = new()
        {
            PlannedOutputQuantity = 20m,
            WorkCenterId = wc.Id,
            DestinationWarehouseId = WarehouseId
        };

        // Act
        Result<ProductionOrderDetailDto> result = await _sut.UpdateHeaderAsync(order.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.MoNotEditable);
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task GetById_NotFound_ReturnsMoNotFound()
    {
        // Act
        Result<ProductionOrderDetailDto> result = await _sut.GetByIdAsync(99999, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.MoNotFound);
        result.StatusCode.Should().Be(404);
    }

    [Test]
    public async Task Search_DefaultSort_SortsByCreatedDateDescending()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        DateTime now = DateTime.UtcNow;
        ProductionOrder o1 = await SeedProductionOrderAsync(wc.Id).ConfigureAwait(false);
        o1.CreatedAtUtc = now.AddDays(-5);
        ProductionOrder o2 = await SeedProductionOrderAsync(wc.Id).ConfigureAwait(false);
        o2.CreatedAtUtc = now.AddDays(-1);
        ProductionOrder o3 = await SeedProductionOrderAsync(wc.Id).ConfigureAwait(false);
        o3.CreatedAtUtc = now.AddDays(-3);
        await Context.SaveChangesAsync().ConfigureAwait(false);
        SearchProductionOrdersRequest request = new();

        // Act
        Result<PaginatedResponse<ProductionOrderDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        IReadOnlyList<ProductionOrderDto> items = result.Value!.Items;
        items.Should().HaveCount(3);
        items[0].Id.Should().Be(o2.Id);
        items[1].Id.Should().Be(o3.Id);
        items[2].Id.Should().Be(o1.Id);
    }

    private CreateProductionOrderRequest BuildCreateRequest(int workCenterId, decimal plannedOutputQuantity = 10m)
    {
        return new CreateProductionOrderRequest
        {
            ParentProductId = ParentProductId,
            BomId = BomId,
            PlannedOutputQuantity = plannedOutputQuantity,
            WorkCenterId = workCenterId,
            DestinationWarehouseId = WarehouseId
        };
    }

    private void ConfigureProductMock(bool active)
    {
        _mockInventoryClient
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<ProductDetailDto>.Success(new ProductDetailDto
                {
                    Id = id,
                    Code = $"PROD-{id}",
                    Name = "Stub Product",
                    UnitOfMeasureId = 1,
                    UnitOfMeasureName = "EA",
                    RequiresBatchTracking = false,
                    IsActive = active,
                    CreatedAtUtc = DateTime.UtcNow
                }));
    }

    private void ConfigureBomMock()
    {
        _mockInventoryClient
            .Setup(c => c.GetBomByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<BomDetailDto>.Success(new BomDetailDto
                {
                    Id = id,
                    ParentProductId = ParentProductId,
                    ParentProductName = "Parent",
                    Name = "BOM-Stub",
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow,
                    Lines =
                    [
                        new BomLineDto { Id = 1, BillOfMaterialsId = id, ChildProductId = 101, ChildProductName = "A", Quantity = 2m },
                        new BomLineDto { Id = 2, BillOfMaterialsId = id, ChildProductId = 102, ChildProductName = "B", Quantity = 3m }
                    ]
                }));
    }

    private void ConfigureWarehouseMock()
    {
        _mockInventoryClient
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<WarehouseDetailDto>.Success(new WarehouseDetailDto
                {
                    Id = id,
                    Code = $"WH-{id}",
                    Name = "Stub WH",
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow,
                    Zones = Array.Empty<ZoneDto>()
                }));
    }
}
