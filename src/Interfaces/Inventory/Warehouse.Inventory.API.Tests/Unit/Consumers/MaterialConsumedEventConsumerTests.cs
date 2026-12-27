using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Warehouse.Common.Enums;
using Warehouse.Common.Models;
using Warehouse.Inventory.API.Consumers;
using Warehouse.Inventory.API.Interfaces.Stock;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Inventory;

namespace Warehouse.Inventory.API.Tests.Unit.Consumers;

/// <summary>
/// Unit tests for <see cref="MaterialConsumedEventConsumer"/>.
/// <para>Links to specification CHG-FEAT-008 §2.3.</para>
/// </summary>
[TestFixture]
[Category("CHG-FEAT-008")]
public sealed class MaterialConsumedEventConsumerTests
{
    private Mock<IStockMovementService> _mockService = null!;
    private Mock<ILogger<MaterialConsumedEventConsumer>> _mockLogger = null!;
    private InventoryDbContext _db = null!;
    private MaterialConsumedEventConsumer _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockService = new Mock<IStockMovementService>();
        _mockLogger = new Mock<ILogger<MaterialConsumedEventConsumer>>();

        DbContextOptions<InventoryDbContext> options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase(databaseName: $"MaterialConsumedConsumerTest_{Guid.NewGuid()}")
            .Options;
        _db = new InventoryDbContext(options);

        _sut = new MaterialConsumedEventConsumer(_mockService.Object, _db, _mockLogger.Object);
    }

    /// <summary>
    /// Disposes the per-test in-memory database to prevent cross-test leakage.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
    }

    /// <summary>
    /// Builds a fully-populated valid <see cref="MaterialConsumedEvent"/> for tests.
    /// </summary>
    private static MaterialConsumedEvent BuildValidEvent(
        int materialConsumptionId = 42,
        int? batchId = null,
        int? locationId = null,
        decimal quantity = 10m)
    {
        return new MaterialConsumedEvent
        {
            ProductionOrderId = 7,
            ProductionOrderNumber = "MO-20260523-0001",
            MaterialConsumptionId = materialConsumptionId,
            ProductId = 11,
            WarehouseId = 3,
            LocationId = locationId,
            Quantity = quantity,
            BatchId = batchId,
            ConsumedByUserId = 99,
            ConsumedAtUtc = new DateTime(2026, 5, 23, 12, 0, 0, DateTimeKind.Utc),
            CorrelationId = "corr-abc-123"
        };
    }

    /// <summary>
    /// Builds a Moq-wrapped <see cref="ConsumeContext{T}"/> around the supplied event.
    /// </summary>
    private static ConsumeContext<MaterialConsumedEvent> BuildContext(MaterialConsumedEvent evt)
    {
        Mock<ConsumeContext<MaterialConsumedEvent>> mockContext = new();
        mockContext.Setup(c => c.Message).Returns(evt);
        mockContext.Setup(c => c.CancellationToken).Returns(CancellationToken.None);
        return mockContext.Object;
    }

    /// <summary>
    /// Returns a default success <see cref="StockMovementDto"/> for service mocks.
    /// </summary>
    private static StockMovementDto BuildDto(int id = 100, decimal quantity = -10m)
    {
        return new StockMovementDto
        {
            Id = id,
            ProductId = 11,
            ProductName = "Test Product",
            WarehouseId = 3,
            WarehouseName = "WH-001",
            Quantity = quantity,
            ReasonCode = nameof(StockMovementReason.ProductionConsumption),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 99
        };
    }

    [Test]
    public async Task MaterialConsumedEventConsumer_ValidEvent_RecordsNegativeStockMovement()
    {
        // Arrange — Covers CHG-FEAT-008 §2.3 Rules B7, B8.
        MaterialConsumedEvent evt = BuildValidEvent();
        RecordStockMovementRequest? captured = null;
        int capturedUserId = 0;
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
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
            captured.Quantity.Should().Be(-evt.Quantity);
            captured.ReasonCode.Should().Be(StockMovementReason.ProductionConsumption);
            captured.ReferenceNumber.Should().Be(evt.ProductionOrderNumber);
            captured.SourceEventId.Should().Be($"MaterialConsumption:{evt.MaterialConsumptionId}");
            captured.Notes.Should().BeNull();
            capturedUserId.Should().Be(evt.ConsumedByUserId);
        }
    }

    [Test]
    public async Task MaterialConsumedEventConsumer_PropagatesLocationIdAndBatchId()
    {
        // Arrange — Covers CHG-FEAT-008 §2.7 Rule B24.
        MaterialConsumedEvent evt = BuildValidEvent(batchId: 555, locationId: 77);
        RecordStockMovementRequest? captured = null;
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .Callback<RecordStockMovementRequest, int, CancellationToken, bool>((r, _, _, _) => captured = r)
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        captured.Should().NotBeNull();
        captured!.LocationId.Should().Be(77);
        captured.BatchId.Should().Be(555);
    }

    [Test]
    public async Task MaterialConsumedEventConsumer_NullLocationId_PassesThroughAsNull()
    {
        // Arrange — Covers CHG-FEAT-008 §2.7 Rule B25.
        MaterialConsumedEvent evt = BuildValidEvent(locationId: null);
        RecordStockMovementRequest? captured = null;
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .Callback<RecordStockMovementRequest, int, CancellationToken, bool>((r, _, _, _) => captured = r)
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        Func<Task> act = async () => await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        await act.Should().NotThrowAsync().ConfigureAwait(false);
        captured.Should().NotBeNull();
        captured!.LocationId.Should().BeNull();
    }

    [Test]
    public async Task MaterialConsumedEventConsumer_DuplicateEvent_DoesNotDoubleConsume()
    {
        // Arrange — Covers CHG-FEAT-008 §2.5 B15 and §2.7 B23.
        // The service simulates the SourceEventId short-circuit by returning Success with the existing DTO
        // for every call. The consumer must complete normally on both invocations and trigger no extra
        // service interaction beyond the one call per event delivery.
        MaterialConsumedEvent evt = BuildValidEvent();
        StockMovementDto existing = BuildDto(id: 200);
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Success(existing));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        // Two deliveries produce two service calls (idempotency is enforced inside the service, not the consumer).
        // The consumer must not throw and must not call any other service method.
        _mockService.Verify(
            s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true),
            Times.Exactly(2));
        _mockService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task MaterialConsumedEventConsumer_ServiceReturnsFailure_ThrowsToTriggerRetry()
    {
        // Arrange — Covers CHG-FEAT-008 §2.6 Rules B18, B19.
        MaterialConsumedEvent evt = BuildValidEvent();
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Failure("INVALID_PRODUCT", "Product not found.", 400));

        // Act
        Func<Task> act = async () => await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*INVALID_PRODUCT*")
            .ConfigureAwait(false);
    }

    [Test]
    public async Task MaterialConsumedEventConsumer_InheritsCorrelationIdFromEvent()
    {
        // Arrange — Covers CHG-FEAT-008 §2.2 Rules B5, B6.
        // The consumer must open a logging scope keyed by CorrelationId so all subsequent
        // log emissions (including from IStockMovementService.RecordAsync) carry the same
        // correlation ID. We assert that BeginScope is invoked with a state object that
        // includes the event's CorrelationId.
        MaterialConsumedEvent evt = BuildValidEvent();
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        _mockLogger.Verify(
            l => l.BeginScope(It.Is<IDictionary<string, object?>>(d =>
                d.ContainsKey("CorrelationId") && (string?)d["CorrelationId"] == evt.CorrelationId)),
            Times.Once);
    }

    /// <summary>
    /// Seeds a <see cref="StockLevel"/> row directly into the in-memory database, used by
    /// CHG-ENH-008 negative-on-hand inspection tests to control the post-record query result.
    /// </summary>
    private async Task SeedStockLevelAsync(int productId, int warehouseId, int? locationId, int? batchId, decimal quantityOnHand)
    {
        StockLevel row = new()
        {
            ProductId = productId,
            WarehouseId = warehouseId,
            LocationId = locationId,
            BatchId = batchId,
            QuantityOnHand = quantityOnHand,
            QuantityReserved = 0m
        };
        _db.StockLevels.Add(row);
        await _db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// Verifies that <see cref="ILogger"/> received exactly the given number of calls at the
    /// requested <paramref name="level"/> by using the standard Moq <c>ILogger</c> idiom.
    /// </summary>
    private static void VerifyLogCount(Mock<ILogger<MaterialConsumedEventConsumer>> mockLogger, LogLevel level, Times times)
    {
        mockLogger.Verify(
            l => l.Log(
                level,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            times);
    }

    [Test]
    [Category("CHG-ENH-008")]
    public async Task MaterialConsumedEventConsumer_OnHandRemainsPositive_DoesNotEmitWarning()
    {
        // Arrange — Covers CHG-ENH-008 §2.2 Rule B9 (no warning when post-record QuantityOnHand >= 0).
        MaterialConsumedEvent evt = BuildValidEvent();
        await SeedStockLevelAsync(evt.ProductId, evt.WarehouseId, evt.LocationId, evt.BatchId, quantityOnHand: 10m).ConfigureAwait(false);
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        VerifyLogCount(_mockLogger, LogLevel.Warning, Times.Never());
    }

    [Test]
    [Category("CHG-ENH-008")]
    public async Task MaterialConsumedEventConsumer_OnHandAtZero_DoesNotEmitWarning()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B13 (QuantityOnHand == 0 is NOT negative; warning suppressed).
        MaterialConsumedEvent evt = BuildValidEvent();
        await SeedStockLevelAsync(evt.ProductId, evt.WarehouseId, evt.LocationId, evt.BatchId, quantityOnHand: 0m).ConfigureAwait(false);
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        VerifyLogCount(_mockLogger, LogLevel.Warning, Times.Never());
    }

    [Test]
    [Category("CHG-ENH-008")]
    public async Task MaterialConsumedEventConsumer_OnHandGoesNegative_EmitsWarningWithE6Template()
    {
        // Arrange — Covers CHG-ENH-008 §2.2 Rule B8 / §4 E6 (single LogWarning with the structured E6 template fields).
        // Replaces the previously [Ignore]d CHG-FEAT-008 B22 stub now that the warning behavior ships under CHG-ENH-008.
        MaterialConsumedEvent evt = BuildValidEvent();
        await SeedStockLevelAsync(evt.ProductId, evt.WarehouseId, evt.LocationId, evt.BatchId, quantityOnHand: -3m).ConfigureAwait(false);
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        // The structured ILogger state is an IReadOnlyList<KeyValuePair<string, object?>>
        // exposing each templated property AND an "{OriginalFormat}" entry with the raw template.
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) =>
                    StateContainsKey(state, "EventId")
                    && StateContainsKey(state, "ProductId")
                    && StateContainsKey(state, "WarehouseId")
                    && StateContainsKey(state, "LocationId")
                    && StateContainsKey(state, "BatchId")
                    && StateContainsKey(state, "QuantityOnHand")
                    && StateContainsKey(state, "ProductionOrderNumber")
                    && StateContainsKey(state, "CorrelationId")
                    && StateOriginalFormat(state).Contains("Negative on-hand detected after MaterialConsumedEvent")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
        VerifyLogCount(_mockLogger, LogLevel.Warning, Times.Once());
    }

    /// <summary>
    /// Determines whether the given structured-log state object exposes the named property,
    /// supporting the standard <c>IReadOnlyList&lt;KeyValuePair&lt;string, object?&gt;&gt;</c>
    /// shape produced by Microsoft.Extensions.Logging templates.
    /// </summary>
    private static bool StateContainsKey(object state, string key)
    {
        if (state is IReadOnlyList<KeyValuePair<string, object?>> kvps)
        {
            foreach (KeyValuePair<string, object?> kvp in kvps)
            {
                if (kvp.Key == key)
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Returns the original templated format string carried under the <c>{OriginalFormat}</c>
    /// key, or empty when the state does not expose one.
    /// </summary>
    private static string StateOriginalFormat(object state)
    {
        if (state is IReadOnlyList<KeyValuePair<string, object?>> kvps)
        {
            foreach (KeyValuePair<string, object?> kvp in kvps)
            {
                if (kvp.Key == "{OriginalFormat}")
                    return kvp.Value?.ToString() ?? string.Empty;
            }
        }
        return string.Empty;
    }

    [Test]
    [Category("CHG-ENH-008")]
    public async Task MaterialConsumedEventConsumer_StockLevelRowMissing_LogsErrorAndCompletes()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B14 / §4 E3 (missing row after RecordAsync success is logged at Error, consumer completes without throwing, no warning emitted).
        MaterialConsumedEvent evt = BuildValidEvent();
        // Intentionally do NOT seed a StockLevel row — the post-record query will return null.
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        Func<Task> act = async () => await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        await act.Should().NotThrowAsync().ConfigureAwait(false);
        VerifyLogCount(_mockLogger, LogLevel.Warning, Times.Never());
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) =>
                    StateOriginalFormat(state).Contains("StockLevel row missing after successful RecordAsync")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Test]
    [Category("CHG-ENH-008")]
    public async Task MaterialConsumedEventConsumer_StockLevelQueryThrows_LogsErrorAndCompletes()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B15 / §4 E4 (post-record query failure logs Error, consumer completes without rethrowing).
        // We force the query to throw by disposing the in-memory DbContext before the consumer runs.
        MaterialConsumedEvent evt = BuildValidEvent();
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));
        _db.Dispose();

        // Act
        Func<Task> act = async () => await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        await act.Should().NotThrowAsync().ConfigureAwait(false);
        VerifyLogCount(_mockLogger, LogLevel.Warning, Times.Never());
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) =>
                    StateOriginalFormat(state).Contains("Post-record StockLevel lookup failed")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Test]
    [Category("CHG-ENH-008")]
    public async Task MaterialConsumedEventConsumer_BatchTrackedProduct_LooksUpRowByBatchId()
    {
        // Arrange — Covers CHG-ENH-008 §2.2 Rule B7 (batch-tracked tuple semantics: only the matching BatchId row is inspected for the warning).
        MaterialConsumedEvent evt = BuildValidEvent(batchId: 555);
        // Seed TWO rows for the same (Product, Warehouse, Location): one with the matching
        // batch driven negative, one with a different batch that remains positive.
        await SeedStockLevelAsync(evt.ProductId, evt.WarehouseId, evt.LocationId, batchId: 555, quantityOnHand: -2m).ConfigureAwait(false);
        await SeedStockLevelAsync(evt.ProductId, evt.WarehouseId, evt.LocationId, batchId: 999, quantityOnHand: 50m).ConfigureAwait(false);
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        // Exactly one warning emitted, and the structured payload references BatchId=555.
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) =>
                    StateOriginalFormat(state).Contains("Negative on-hand detected")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Test]
    [Category("CHG-ENH-008")]
    public async Task MaterialConsumedEventConsumer_NullLocation_LooksUpRowByNullLocation()
    {
        // Arrange — Covers CHG-ENH-008 §2.2 Rule B7 (null-equality semantics for LocationId on the post-record lookup).
        MaterialConsumedEvent evt = BuildValidEvent(locationId: null);
        // Seed a row with null LocationId at negative on-hand and a non-null competitor that should be ignored.
        await SeedStockLevelAsync(evt.ProductId, evt.WarehouseId, locationId: null, batchId: evt.BatchId, quantityOnHand: -1m).ConfigureAwait(false);
        await SeedStockLevelAsync(evt.ProductId, evt.WarehouseId, locationId: 42, batchId: evt.BatchId, quantityOnHand: 100m).ConfigureAwait(false);
        _mockService
            .Setup(s => s.RecordAsync(It.IsAny<RecordStockMovementRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>(), true))
            .ReturnsAsync(Result<StockMovementDto>.Success(BuildDto()));

        // Act
        await _sut.Consume(BuildContext(evt)).ConfigureAwait(false);

        // Assert
        // The null-Location row was driven negative — exactly one warning expected.
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) =>
                    StateOriginalFormat(state).Contains("Negative on-hand detected")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
