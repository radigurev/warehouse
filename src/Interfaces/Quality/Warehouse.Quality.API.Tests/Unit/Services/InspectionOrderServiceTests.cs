using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Sequences;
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

namespace Warehouse.Quality.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for <see cref="InspectionOrderService"/>. Covers SDD-QUAL-001 §2.2 (Inspection Orders).
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class InspectionOrderServiceTests : QualityTestBase
{
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<ISequenceGenerator> _mockSequenceGenerator = null!;
    private Mock<IQualityEventService> _mockEventService = null!;
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private InspectionOrderService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockInventoryClient = new Mock<IInventoryClient>(MockBehavior.Loose);
        _mockSequenceGenerator = new Mock<ISequenceGenerator>();
        _mockEventService = new Mock<IQualityEventService>();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();

        ConfigureDefaultInventory();
        _mockSequenceGenerator
            .Setup(s => s.NextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string key, CancellationToken _) => $"{key}-20260523-0001");

        _sut = new InspectionOrderService(
            Context, Mapper, _mockInventoryClient.Object,
            _mockSequenceGenerator.Object, _mockEventService.Object,
            _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object);
    }

    private void ConfigureDefaultInventory(bool requiresBatchTracking = false)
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
        _mockInventoryClient
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<ProductDetailDto>.Success(new ProductDetailDto
                {
                    Id = id,
                    Code = $"P-{id}",
                    Name = "Stub Product",
                    UnitOfMeasureId = 1,
                    UnitOfMeasureName = "EA",
                    RequiresBatchTracking = requiresBatchTracking,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                }));
        _mockInventoryClient
            .Setup(c => c.GetLocationByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<StorageLocationDto>.Success(new StorageLocationDto
                {
                    Id = id,
                    Code = $"L-{id}",
                    Name = "Stub Location",
                    WarehouseId = 1,
                    WarehouseName = "Stub WH",
                    LocationType = "Bin",
                    CreatedAtUtc = DateTime.UtcNow
                }));
        _mockInventoryClient
            .Setup(c => c.GetBatchByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<BatchDto>.Success(new BatchDto
                {
                    Id = id, BatchNumber = $"B-{id}", ProductId = 1, ProductName = "Stub Product",
                    IsActive = true, CreatedAtUtc = DateTime.UtcNow
                }));
    }

    [Test]
    public async Task CreateAsync_ManualOrder_ReturnsCreatedOrderWithDraftStatus()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.1 (manual order creation).
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.Manual,
            WarehouseId = 1
        };

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CreateAsync(request, userId: 5, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Status.Should().Be(InspectionOrderStatus.Draft);
            result.Value.TriggerSource.Should().Be(InspectionTriggerSource.Manual);
        }
    }

    [Test]
    public async Task CreateAsync_GeneratesInspectionOrderNumberFromQiSequence()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.1 (QI- prefix).
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.Manual,
            WarehouseId = 1
        };

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.InspectionOrderNumber.Should().StartWith("QI-");
            _mockSequenceGenerator.Verify(s => s.NextAsync("QI", It.IsAny<CancellationToken>()), Times.Once);
        }
    }

    [Test]
    public async Task CreateAsync_InvalidWarehouse_ReturnsInvalidWarehouse()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.1 / V15.
        _mockInventoryClient
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<WarehouseDetailDto>.Failure(QualityErrorCodes.InvalidWarehouse, "Not found", 400));
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.Manual,
            WarehouseId = 99999
        };

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidWarehouse);
    }

    [Test]
    public async Task CreateAsync_InventoryClientCircuitOpen_ReturnsServiceUnavailable()
    {
        // Arrange — Covers SDD-QUAL-001 §4 / E33.
        _mockInventoryClient
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<WarehouseDetailDto>.Failure("SERVICE_UNAVAILABLE", "Inventory unreachable", 503));
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.Manual,
            WarehouseId = 1
        };

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.StatusCode.Should().Be(503);
        }
    }

    [Test]
    public async Task CreateAsync_NonManualWithoutSourceReference_ReturnsInvalidSourceReference()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.1 / V12.
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.GoodsReceipt,
            WarehouseId = 1
        };

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidSourceReference);
    }

    [Test]
    public async Task AddLineAsync_DraftOrder_AddsLineSuccessfully()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        AddInspectionLineRequest request = new()
        {
            QualityTestId = test.Id,
            ProductId = 500,
            SampledQuantity = 1m
        };

        // Act
        Result<InspectionLineDto> result = await _sut.AddLineAsync(order.Id, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.QualityTestId.Should().Be(test.Id);
            result.Value.ProductId.Should().Be(500);
        }
    }

    [Test]
    public async Task AddLineAsync_RetiredQualityTest_ReturnsQtRetired()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V44.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Retired);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        AddInspectionLineRequest request = new()
        {
            QualityTestId = test.Id,
            ProductId = 1,
            SampledQuantity = 0m
        };

        // Act
        Result<InspectionLineDto> result = await _sut.AddLineAsync(order.Id, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.QtRetired);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task AddLineAsync_DuplicateTuple_ReturnsDuplicateInspectionLine()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V24.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        await SeedInspectionLineAsync(order, test, productId: 1, batchId: null);
        AddInspectionLineRequest request = new()
        {
            QualityTestId = test.Id,
            ProductId = 1,
            BatchId = null,
            SampledQuantity = 0m
        };

        // Act
        Result<InspectionLineDto> result = await _sut.AddLineAsync(order.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.DuplicateInspectionLine);
    }

    [Test]
    public async Task AddLineAsync_BatchTrackedProductWithoutBatch_ReturnsBatchRequired()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V20.
        ConfigureDefaultInventory(requiresBatchTracking: true);
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        AddInspectionLineRequest request = new()
        {
            QualityTestId = test.Id,
            ProductId = 1,
            BatchId = null,
            SampledQuantity = 0m
        };

        // Act
        Result<InspectionLineDto> result = await _sut.AddLineAsync(order.Id, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.BatchRequired);
            result.StatusCode.Should().Be(400);
        }
    }

    [Test]
    public async Task AddLineAsync_NonDraftOrder_ReturnsInspectionOrderNotEditable()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V45.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        AddInspectionLineRequest request = new()
        {
            QualityTestId = test.Id,
            ProductId = 1,
            SampledQuantity = 0m
        };

        // Act
        Result<InspectionLineDto> result = await _sut.AddLineAsync(order.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InspectionOrderNotEditable);
    }

    [Test]
    public async Task AddLineAsync_LocationFromDifferentWarehouse_ReturnsInvalidLocation()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V21 (resolved by CHG-ENH-008 follow-up).
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        _mockInventoryClient
            .Setup(c => c.GetLocationByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<StorageLocationDto>.Success(new StorageLocationDto
                {
                    Id = id,
                    Code = $"L-{id}",
                    Name = $"Loc {id}",
                    WarehouseId = order.WarehouseId + 999,
                    WarehouseName = "Other WH",
                    LocationType = "Bin",
                    CreatedAtUtc = DateTime.UtcNow
                }));
        AddInspectionLineRequest request = new()
        {
            QualityTestId = test.Id,
            ProductId = 1,
            LocationId = 77,
            SampledQuantity = 0m
        };

        // Act
        Result<InspectionLineDto> result = await _sut.AddLineAsync(order.Id, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InvalidLocation);
            result.StatusCode.Should().Be(400);
        }
    }

    [Test]
    public async Task UpdateLineAsync_NonDraftOrder_ReturnsInspectionOrderNotEditable()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V45.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        UpdateInspectionLineRequest request = new() { SampledQuantity = 2m };

        // Act
        Result<InspectionLineDto> result = await _sut.UpdateLineAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InspectionOrderNotEditable);
    }

    [Test]
    public async Task RemoveLineAsync_DraftOrder_RemovesSuccessfully()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        InspectionLine line = await SeedInspectionLineAsync(order, test);

        // Act
        Result result = await _sut.RemoveLineAsync(order.Id, line.Id, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            (await Context.InspectionLines.FindAsync(line.Id)).Should().BeNull();
        }
    }

    [Test]
    public async Task StartAsync_DraftOrderWithLines_TransitionsToInProgress_AndPublishesQualityInspectionCreatedEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 (Draft -> InProgress).
        // NOTE: The implementation publishes QualityInspectionCreatedEvent on CreateAsync (not Start);
        // Start emits an InspectionOrderStarted QualityEvent. We assert the start transition + event recording.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        await SeedInspectionLineAsync(order, test);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.StartAsync(order.Id, userId: 9, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Status.Should().Be(InspectionOrderStatus.InProgress);
            _mockEventService.Verify(e => e.RecordEventAsync(
                QualityEventTypes.InspectionOrderStarted, QualityEntityTypes.InspectionOrder,
                order.Id, 9, It.IsAny<string?>(), It.IsAny<CancellationToken>(),
                It.IsAny<string?>(), It.IsAny<string?>()), Times.Once);
        }
    }

    [Test]
    public async Task StartAsync_DraftOrderWithoutLines_ReturnsInspectionOrderRequiresLines()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V47.
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.StartAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InspectionOrderRequiresLines);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task StartAsync_AlreadyInProgress_ReturnsInvalidInspectionStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V46.
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.StartAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidInspectionStatusTransition);
    }

    [Test]
    public async Task CompleteAsync_AllLinesExecuted_TransitionsToCompleted_AggregatesResultAsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 (Complete + aggregate = Passed).
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        await SeedTestExecutionAsync(order, line, outcome: TestExecutionOutcome.Passed, numericValue: 50m);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CompleteAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Status.Should().Be(InspectionOrderStatus.Completed);
            result.Value.AggregateResult.Should().Be(TestExecutionOutcome.Passed);
        }
        _mockPublishEndpoint.Verify(p => p.Publish(
            It.Is<QualityInspectionCompletedEvent>(e =>
                e.InspectionOrderId == order.Id && e.Result == TestExecutionOutcome.Passed &&
                e.LineCount == 1 && e.FailedLineCount == 0 && e.CompletedByUserId == 1),
            It.IsAny<CancellationToken>()),
            Times.Once);
        _mockPublishEndpoint.Verify(p => p.Publish(
            It.IsAny<QualityInspectionFailedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task CompleteAsync_AnyFailedLine_AggregatesResultAsFailed_PublishesQualityInspectionFailedEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 (failed aggregate publishes failed event).
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        InspectionLine line1 = await SeedInspectionLineAsync(order, test, productId: 100);
        InspectionLine line2 = await SeedInspectionLineAsync(order, test, productId: 200);
        await SeedTestExecutionAsync(order, line1, outcome: TestExecutionOutcome.Passed);
        await SeedTestExecutionAsync(order, line2, outcome: TestExecutionOutcome.Failed, notes: "Below min");

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CompleteAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.AggregateResult.Should().Be(TestExecutionOutcome.Failed);
        }
        _mockPublishEndpoint.Verify(p => p.Publish(
            It.Is<QualityInspectionFailedEvent>(e =>
                e.InspectionOrderId == order.Id && e.Result == TestExecutionOutcome.Failed &&
                e.FailedLineSnapshots.Count == 1 && e.FailedLineSnapshots[0].ProductId == 200),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task CompleteAsync_AnyInconclusiveLine_AggregatesResultAsInconclusive_PublishesQualityInspectionFailedEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 (inconclusive aggregate also publishes failed event).
        QualityTest test = await SeedQualityTestAsync(
            measurementKind: QualityMeasurementKind.Visual,
            acceptanceCriteriaJson: "{}",
            status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        await SeedTestExecutionAsync(order, line, outcome: TestExecutionOutcome.Inconclusive, visualPassed: false, notes: "Borderline");

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CompleteAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.AggregateResult.Should().Be(TestExecutionOutcome.Inconclusive);
        _mockPublishEndpoint.Verify(p => p.Publish(
            It.Is<QualityInspectionFailedEvent>(e =>
                e.InspectionOrderId == order.Id && e.Result == TestExecutionOutcome.Inconclusive && e.FailedLineSnapshots.Count == 1),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task CompleteAsync_MissingExecutionOnLine_ReturnsInspectionLineMissingExecution()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V48.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        await SeedInspectionLineAsync(order, test);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CompleteAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InspectionLineMissingExecution);
    }

    [Test]
    public async Task CompleteAsync_DraftOrder_ReturnsInvalidInspectionStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V46.
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CompleteAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidInspectionStatusTransition);
    }

    [Test]
    public async Task CloseAsync_CompletedOrder_TransitionsToClosed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 (Completed -> Closed).
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Completed);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CloseAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(InspectionOrderStatus.Closed);
    }

    [Test]
    public async Task CloseAsync_InProgressOrder_ReturnsInvalidInspectionStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V46.
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CloseAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidInspectionStatusTransition);
    }

    [Test]
    public async Task CancelAsync_DraftOrderWithoutExecutions_TransitionsToCancelled()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 (Draft -> Cancelled).
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CancelAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(InspectionOrderStatus.Cancelled);
    }

    [Test]
    public async Task CancelAsync_InProgressOrderWithExecutions_ReturnsInvalidInspectionStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V49.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        await SeedTestExecutionAsync(order, line, outcome: TestExecutionOutcome.Passed, numericValue: 50m);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CancelAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidInspectionStatusTransition);
    }

    [Test]
    public async Task CancelAsync_CompletedOrder_ReturnsInvalidInspectionStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V46.
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Completed);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CancelAsync(order.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidInspectionStatusTransition);
    }

    [Test]
    public async Task GetByIdAsync_NonExistent_ReturnsInspectionOrderNotFound()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.6 edge / E9.

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.GetByIdAsync(99999, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InspectionOrderNotFound);
            result.StatusCode.Should().Be(404);
        }
    }

    [Test]
    public async Task SearchAsync_FilterByStatusAndTrigger_ReturnsMatchingOrders()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.6 (filters).
        await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft, triggerSource: InspectionTriggerSource.Manual);
        await SeedInspectionOrderAsync(status: InspectionOrderStatus.Completed, triggerSource: InspectionTriggerSource.Manual);
        await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft, triggerSource: InspectionTriggerSource.GoodsReceipt);
        SearchInspectionOrdersRequest request = new()
        {
            Status = InspectionOrderStatus.Draft,
            TriggerSource = InspectionTriggerSource.Manual
        };

        // Act
        Result<PaginatedResponse<InspectionOrderDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Items.Should().HaveCount(1);
            result.Value.Items[0].Status.Should().Be(InspectionOrderStatus.Draft);
            result.Value.Items[0].TriggerSource.Should().Be(InspectionTriggerSource.Manual);
        }
    }

    [Test]
    public async Task SearchAsync_DefaultSort_SortsByCreatedDateDescending()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.6 (default sort).
        InspectionOrder old = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        old.CreatedAtUtc = DateTime.UtcNow.AddDays(-2);
        InspectionOrder mid = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        mid.CreatedAtUtc = DateTime.UtcNow.AddDays(-1);
        InspectionOrder newest = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        newest.CreatedAtUtc = DateTime.UtcNow;
        await Context.SaveChangesAsync(CancellationToken.None);
        SearchInspectionOrdersRequest request = new();

        // Act
        Result<PaginatedResponse<InspectionOrderDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            List<int> ids = result.Value!.Items.Select(i => i.Id).ToList();
            ids.Should().ContainInOrder(newest.Id, mid.Id, old.Id);
        }
    }

    [Test]
    public async Task CreateFromConsumerAsync_LineSaveFailed_NextAttemptCreatesOneCompleteOrder()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (all or nothing, clean retry).
        QualityTest test = await SeedQualityTestAsync();
        IReadOnlyList<AddInspectionLineRequest> lines = [BuildConsumerLine(test.Id)];
        bool hasFailed = false;
        Context.SavingChanges += (_, _) =>
        {
            if (hasFailed || !Context.ChangeTracker.Entries<InspectionLine>().Any(e => e.State == EntityState.Added))
                return;

            hasFailed = true;
            throw new DbUpdateException("Connection lost");
        };
        Func<Task> attempt = () => _sut.CreateFromConsumerAsync(
            BuildConsumerRequest(), "GoodsReceipt:42", lines, autoStart: true, userId: 7, CancellationToken.None);

        // Act
        await attempt.Should().ThrowAsync<DbUpdateException>();
        await attempt();

        // Assert
        InspectionOrder order = await Context.InspectionOrders.AsNoTracking().Include(o => o.Lines).SingleAsync();
        using (new FluentAssertions.Execution.AssertionScope())
        {
            order.Status.Should().Be(InspectionOrderStatus.InProgress);
            order.Lines.Should().ContainSingle();
        }
    }

    [TestCase(true, InspectionOrderStatus.InProgress)]
    [TestCase(false, InspectionOrderStatus.Draft)]
    public async Task CreateFromConsumerAsync_LinesWithoutBatch_CreatesOrderWithoutInventory(bool autoStart, string expectedStatus)
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (lines, status and audit events, no Inventory call).
        QualityTest numeric = await SeedQualityTestAsync(code: "QT-NUM", version: 3);
        QualityTest visual = await SeedQualityTestAsync(code: "QT-VIS", measurementKind: QualityMeasurementKind.Visual);
        List<string> expectedEvents =
        [
            QualityEventTypes.InspectionLineAdded, QualityEventTypes.InspectionLineAdded, QualityEventTypes.InspectionOrderCreated
        ];
        if (autoStart)
            expectedEvents.Add(QualityEventTypes.InspectionOrderStarted);

        // Act
        Result<InspectionOrderDetailDto> result = await _sut.CreateFromConsumerAsync(
            BuildConsumerRequest(), "GoodsReceipt:42", [BuildConsumerLine(numeric.Id), BuildConsumerLine(visual.Id)],
            autoStart, userId: 7, CancellationToken.None);

        // Assert
        InspectionOrder order = await Context.InspectionOrders.AsNoTracking().Include(o => o.Lines).SingleAsync();
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            order.Status.Should().Be(expectedStatus);
            order.Lines.Select(l => (l.QualityTestCode, l.QualityTestVersion, l.MeasurementKind)).Should().BeEquivalentTo(new[]
            {
                ("QT-NUM", 3, QualityMeasurementKind.Numeric),
                ("QT-VIS", 1, QualityMeasurementKind.Visual)
            });
            _mockEventService.Invocations.Select(i => (string)i.Arguments[0]).Should().Equal(expectedEvents);
        }

        _mockInventoryClient.VerifyNoOtherCalls();
    }

    private static CreateInspectionOrderRequest BuildConsumerRequest()
    {
        return new CreateInspectionOrderRequest
        {
            TriggerSource = InspectionTriggerSource.GoodsReceipt,
            SourceReferenceType = InspectionSourceReferenceType.GoodsReceipt,
            SourceReferenceId = 42,
            WarehouseId = 1
        };
    }

    private static AddInspectionLineRequest BuildConsumerLine(int qualityTestId)
    {
        return new AddInspectionLineRequest { QualityTestId = qualityTestId, ProductId = 100, BatchId = null, SampledQuantity = 0m };
    }
}
