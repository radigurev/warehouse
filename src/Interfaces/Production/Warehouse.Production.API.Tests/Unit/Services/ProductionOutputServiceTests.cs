using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Correlation;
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

namespace Warehouse.Production.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for production output recording: validation, persistence, event publish.
/// <para>Links to specification SDD-PROD-001 §2.5.</para>
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class ProductionOutputServiceTests : ProductionTestBase
{
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<IProductionEventService> _mockEventService = null!;
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private ProductionOutputService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockInventoryClient = new Mock<IInventoryClient>();
        _mockEventService = new Mock<IProductionEventService>();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();
        ConfigureProductMock(requiresBatchTracking: false);

        _sut = new ProductionOutputService(
            Context, Mapper, _mockInventoryClient.Object, _mockEventService.Object,
            _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object);
    }

    [Test]
    public async Task Record_ValidOutput_PersistsAndPublishesProductionOutputEvent_WithCorrelationId()
    {
        // Arrange
        _mockCorrelationIdAccessor.SetupGet(a => a.CorrelationId).Returns("corr-1");
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.InProgress).ConfigureAwait(false);
        ProductionOrderLine outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId,
            Quantity = 4m
        };

        // Act
        Result<ProductionOutputDto> result = await _sut.RecordAsync(order.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Quantity.Should().Be(4m);
        _mockPublishEndpoint.Verify(
            p => p.Publish(
                It.Is<ProductionOutputEvent>(e =>
                    e.ProductionOrderId == order.Id && e.ProductionOrderNumber == order.MoNumber &&
                    e.ProductionOutputId == result.Value.Id && e.ProductId == outputLine.ProductId &&
                    e.WarehouseId == order.DestinationWarehouseId && e.Quantity == 4m &&
                    e.ProducedByUserId == 1 && e.CorrelationId == "corr-1"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Record_OrderNotInProgress_ReturnsInvalidStatusTransition()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.Released).ConfigureAwait(false);
        ProductionOrderLine outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId,
            Quantity = 1m
        };

        // Act
        Result<ProductionOutputDto> result = await _sut.RecordAsync(order.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidMoStatusTransition);
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task Record_LineIsInputKind_ReturnsInvalidLineKind()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.InProgress).ConfigureAwait(false);
        ProductionOrderLine inputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Input);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = inputLine.Id,
            ProductId = inputLine.ProductId,
            Quantity = 1m
        };

        // Act
        Result<ProductionOutputDto> result = await _sut.RecordAsync(order.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidOutputProduct);
        result.StatusCode.Should().Be(400);
    }

    [Test]
    public async Task Record_ProductRequiresBatchTracking_BatchMissing_ReturnsBatchRequired()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.InProgress).ConfigureAwait(false);
        ProductionOrderLine outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        ConfigureProductMock(requiresBatchTracking: true);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId,
            Quantity = 1m,
            BatchId = null
        };

        // Act
        Result<ProductionOutputDto> result = await _sut.RecordAsync(order.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.BatchRequired);
    }

    [Test]
    public async Task Record_ProductIdDoesNotMatchLine_ReturnsInvalidOutputProduct()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.InProgress).ConfigureAwait(false);
        ProductionOrderLine outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId + 1000,
            Quantity = 1m
        };

        // Act
        Result<ProductionOutputDto> result = await _sut.RecordAsync(order.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.InvalidOutputProduct);
    }

    [Test]
    public async Task Record_ZeroQuantity_ReturnsInvalidQuantity()
    {
        // Arrange — The service does not itself reject 0 quantity (the validator does that
        // at the controller boundary). Here we assert the validator catches it.
        Warehouse.Production.API.Validators.RecordProductionOutputRequestValidator validator = new();
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = 1,
            ProductId = 100,
            Quantity = 0m
        };

        // Act
        FluentValidation.Results.ValidationResult result = validator.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidQuantity);
    }

    [Test]
    public async Task Record_IncrementsProducedQuantityOnLine()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.InProgress).ConfigureAwait(false);
        ProductionOrderLine outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId,
            Quantity = 6m
        };

        // Act
        await _sut.RecordAsync(order.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        ProductionOrderLine? updated = await Context.ProductionOrderLines.AsNoTracking().FirstOrDefaultAsync(l => l.Id == outputLine.Id).ConfigureAwait(false);
        updated.Should().NotBeNull();
        updated!.ProducedQuantity.Should().Be(6m);
    }

    [Test]
    public async Task Record_AllowsMultipleOutputsAgainstSameLine()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.InProgress).ConfigureAwait(false);
        ProductionOrderLine outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        RecordProductionOutputRequest request1 = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId,
            Quantity = 3m
        };
        RecordProductionOutputRequest request2 = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId,
            Quantity = 2m
        };

        // Act
        Result<ProductionOutputDto> result1 = await _sut.RecordAsync(order.Id, request1, 1, CancellationToken.None).ConfigureAwait(false);
        Result<ProductionOutputDto> result2 = await _sut.RecordAsync(order.Id, request2, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result1.IsSuccess.Should().BeTrue();
        result2.IsSuccess.Should().BeTrue();
        int outputCount = await Context.ProductionOutputs.CountAsync(o => o.ProductionOrderId == order.Id).ConfigureAwait(false);
        outputCount.Should().Be(2);
    }

    [Test]
    public async Task Record_DoesNotPublishEvent_WhenInvalidLine()
    {
        // Arrange — verifies the event is published only on the success path. We use
        // an invalid line lookup to drive the early-return branch and confirm zero publishes.
        WorkCenter wc = await SeedWorkCenterAsync().ConfigureAwait(false);
        ProductionOrder order = await SeedProductionOrderAsync(wc.Id, status: ProductionOrderStatus.InProgress).ConfigureAwait(false);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = 99999,
            ProductId = 100,
            Quantity = 1m
        };

        // Act
        Result<ProductionOutputDto> result = await _sut.RecordAsync(order.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        _mockPublishEndpoint.Verify(
            p => p.Publish(It.IsAny<ProductionOutputEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private void ConfigureProductMock(bool requiresBatchTracking)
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
                    RequiresBatchTracking = requiresBatchTracking,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                }));
    }
}
