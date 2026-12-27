using FluentAssertions;
using MassTransit;
using Microsoft.Extensions.Logging;
using Moq;
using Warehouse.Common.Enums;
using Warehouse.Common.Models;
using Warehouse.Inventory.API.Consumers;
using Warehouse.Inventory.API.Interfaces.Stock;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Inventory;

namespace Warehouse.Inventory.API.Tests.Unit.Consumers;

/// <summary>
/// Unit tests for <see cref="ProductionOutputEventConsumer"/>.
/// <para>Links to specification CHG-FEAT-008 §2.4.</para>
/// </summary>
[TestFixture]
[Category("CHG-FEAT-008")]
public sealed class ProductionOutputEventConsumerTests
{
    private Mock<IStockMovementService> _mockService = null!;
    private Mock<ILogger<ProductionOutputEventConsumer>> _mockLogger = null!;
    private ProductionOutputEventConsumer _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockService = new Mock<IStockMovementService>();
        _mockLogger = new Mock<ILogger<ProductionOutputEventConsumer>>();
        _sut = new ProductionOutputEventConsumer(_mockService.Object, _mockLogger.Object);
    }

    /// <summary>
    /// Builds a fully-populated valid <see cref="ProductionOutputEvent"/> for tests.
    /// </summary>
    private static ProductionOutputEvent BuildValidEvent(
        int productionOutputId = 88,
        int? batchId = null,
        decimal quantity = 25m)
    {
        return new ProductionOutputEvent
        {
            ProductionOrderId = 7,
            ProductionOrderNumber = "MO-20260523-0001",
            ProductionOutputId = productionOutputId,
            ProductId = 22,
            WarehouseId = 3,
            LocationId = 5,
            Quantity = quantity,
            BatchId = batchId,
            ProducedByUserId = 33,
            ProducedAtUtc = new DateTime(2026, 5, 23, 13, 0, 0, DateTimeKind.Utc),
            CorrelationId = "corr-out-456"
        };
    }

    /// <summary>
    /// Builds a Moq-wrapped <see cref="ConsumeContext{T}"/> around the supplied event.
    /// </summary>
    private static ConsumeContext<ProductionOutputEvent> BuildContext(ProductionOutputEvent evt)
    {
        Mock<ConsumeContext<ProductionOutputEvent>> mockContext = new();
        mockContext.Setup(c => c.Message).Returns(evt);
        mockContext.Setup(c => c.CancellationToken).Returns(CancellationToken.None);
        return mockContext.Object;
    }

    /// <summary>
    /// Returns a default success <see cref="StockMovementDto"/> for service mocks.
    /// </summary>
    private static StockMovementDto BuildDto(int id = 300, decimal quantity = 25m)
    {
        return new StockMovementDto
        {
            Id = id,
            ProductId = 22,
            ProductName = "Finished Good",
            WarehouseId = 3,
            WarehouseName = "WH-001",
            Quantity = quantity,
            ReasonCode = nameof(StockMovementReason.ProductionOutput),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 33
        };
    }

    [Test]
    public async Task ProductionOutputEventConsumer_ValidEvent_RecordsPositiveStockMovement()
    {
        // Arrange — Covers CHG-FEAT-008 §2.4 Rules B10, B11.
        ProductionOutputEvent evt = BuildValidEvent();
        RecordStockMovementRequest? captured = null;
        int capturedUserId = 0;
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), false))
            .Callback<RecordStockMovementRequest, int, CancellationToken, bool>((r, u, _, _) => { captured = r; capturedUserId = u; })
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        captured.Should().NotBeNull();
        using (new FluentAssertions.Execution.AssertionScope())
        {
            captured!.ProductId.Should().Be(evt.ProductId);
            captured.WarehouseId.Should().Be(evt.WarehouseId);
            captured.Quantity.Should().Be(evt.Quantity);
            captured.ReasonCode.Should().Be(StockMovementReason.ProductionOutput);
            captured.ReferenceNumber.Should().Be(evt.ProductionOrderNumber);
            captured.SourceEventId.Should().Be($"ProductionOutput:{evt.ProductionOutputId}");
            captured.Notes.Should().BeNull();
            capturedUserId.Should().Be(evt.ProducedByUserId);
        }
    }

    [Test]
    public async Task ProductionOutputEventConsumer_BatchTrackedProduct_PersistsBatchId()
    {
        // Arrange — Covers CHG-FEAT-008 §2.7 Rule B24.
        ProductionOutputEvent evt = BuildValidEvent(batchId: 909);
        RecordStockMovementRequest? captured = null;
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), false))
            .Callback<RecordStockMovementRequest, int, CancellationToken, bool>((r, _, _, _) => captured = r)
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        captured.Should().NotBeNull();
        captured!.BatchId.Should().Be(909);
    }

    [Test]
    public async Task ProductionOutputEventConsumer_DuplicateEvent_DoesNotDoubleProduce()
    {
        // Arrange — Covers CHG-FEAT-008 §2.5 B15 and §2.7 B23.
        ProductionOutputEvent evt = BuildValidEvent();
        StockMovementDto existing = BuildDto(id: 401);
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), false))
            .ReturnsAsync(Result<StockMovementDto>.Success(existing));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        _mockService.Verify(
            s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), false),
            Times.Exactly(2));
        _mockService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task ProductionOutputEventConsumer_ServiceReturnsFailure_ThrowsToTriggerRetry()
    {
        // Arrange — Covers CHG-FEAT-008 §2.6 Rules B18, B19.
        ProductionOutputEvent evt = BuildValidEvent();
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), false))
            .ReturnsAsync(Result<StockMovementDto>.Failure("INVALID_WAREHOUSE", "Warehouse not found.", 400));

        // Act
        Func<Task> act = async () => await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*INVALID_WAREHOUSE*")
            .ConfigureAwait(false);
    }

    [Test]
    [Category("CHG-ENH-008")]
    public void ProductionOutputEventConsumer_DoesNotPerformPostRecordStockLevelQuery()
    {
        // Arrange — Covers CHG-ENH-008 §2.2 Rule B10 (the negative on-hand check MUST NOT be added to ProductionOutputEventConsumer; outputs only increase stock).
        // We verify this structurally: the consumer's constructor MUST NOT accept an InventoryDbContext
        // dependency, because the spec forbids the post-record StockLevel query on this path.
        Type sut = typeof(ProductionOutputEventConsumer);

        // Act
        System.Reflection.ConstructorInfo[] constructors = sut.GetConstructors();
        bool anyCtorTakesDbContext = constructors
            .SelectMany(c => c.GetParameters())
            .Any(p => p.ParameterType.Name == "InventoryDbContext");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(constructors, Has.Length.EqualTo(1),
                "ProductionOutputEventConsumer is expected to declare exactly one public constructor.");
            Assert.That(anyCtorTakesDbContext, Is.False,
                "ProductionOutputEventConsumer MUST NOT depend on InventoryDbContext — outputs only increase stock and cannot drive on-hand negative (CHG-ENH-008 B10).");
        });
    }
}
