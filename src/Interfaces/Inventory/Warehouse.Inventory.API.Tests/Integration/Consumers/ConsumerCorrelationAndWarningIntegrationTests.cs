using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Warehouse.Common.Enums;
using Warehouse.Common.Validation;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Inventory.API.Consumers;
using Warehouse.Inventory.API.Services.Stock;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.API.Validators.Chain;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Inventory.API.Tests.Integration.Consumers;

/// <summary>
/// Integration tests covering CHG-ENH-008 end-to-end behavior: inbound correlation ID
/// propagation through <see cref="InboundCorrelationFilter{T}"/> onto downstream events
/// published by <see cref="StockMovementService"/>, and the negative-on-hand warning
/// emitted by <see cref="MaterialConsumedEventConsumer"/>.
/// <para>Links to specification CHG-ENH-008 §2.1 B1-B5, §2.2 B6-B10, §2.3 B11, B13.</para>
/// </summary>
[TestFixture]
[Category("CHG-ENH-008")]
public sealed class ConsumerCorrelationAndWarningIntegrationTests : InventoryTestBase
{
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private MutableCorrelationIdAccessor _mutableAccessor = null!;
    private CorrelationIdAccessor _compositeAccessor = null!;
    private Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor> _mockHttpContextAccessor = null!;
    private List<object> _capturedPublishedEvents = null!;
    private ServiceProvider _consumeScopeProvider = null!;
    private StockMovementService _service = null!;
    private MaterialConsumedEventConsumer _consumptionConsumer = null!;
    private ProductionOutputEventConsumer _outputConsumer = null!;
    private Mock<ILogger<MaterialConsumedEventConsumer>> _mockConsumerLogger = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();

        _capturedPublishedEvents = new List<object>();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockPublishEndpoint
            .Setup(p => p.Publish(It.IsAny<StockMovementRecordedEvent>(), It.IsAny<CancellationToken>()))
            .Callback<StockMovementRecordedEvent, CancellationToken>((evt, _) => _capturedPublishedEvents.Add(evt))
            .Returns(Task.CompletedTask);
        _mockPublishEndpoint
            .Setup(p => p.Publish(It.IsAny<InventoryEventOccurredEvent>(), It.IsAny<CancellationToken>()))
            .Callback<InventoryEventOccurredEvent, CancellationToken>((evt, _) => _capturedPublishedEvents.Add(evt))
            .Returns(Task.CompletedTask);

        _mutableAccessor = new MutableCorrelationIdAccessor();
        _mockHttpContextAccessor = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
        _mockHttpContextAccessor.SetupGet(a => a.HttpContext).Returns((Microsoft.AspNetCore.Http.HttpContext?)null);
        _compositeAccessor = new CorrelationIdAccessor(_mockHttpContextAccessor.Object, _mutableAccessor);

        ServiceCollection services = new();
        services.AddSingleton<IMutableCorrelationIdAccessor>(_mutableAccessor);
        _consumeScopeProvider = services.BuildServiceProvider();

        // The SufficientStockValidator is intentionally omitted here to simulate the
        // CHG-ENH-008 §2.3 B20 "concurrent consumers race the validator" scenario in which
        // the row legitimately ends up negative after a successful RecordAsync — the spec
        // requires that the warning fire in exactly this case.
        ValidationChain<Warehouse.ServiceModel.Requests.Inventory.RecordStockMovementRequest> validationChain =
            new(new IChainValidator<Warehouse.ServiceModel.Requests.Inventory.RecordStockMovementRequest>[]
            {
                new ProductExistsValidator(Context),
                new BatchTrackingValidator(Context),
                new WarehouseExistsValidator(Context)
            });

        _service = new StockMovementService(
            Context,
            Mapper,
            _mockPublishEndpoint.Object,
            _compositeAccessor,
            validationChain,
            NullLogger<StockMovementService>.Instance);

        _mockConsumerLogger = new Mock<ILogger<MaterialConsumedEventConsumer>>();
        _consumptionConsumer = new MaterialConsumedEventConsumer(_service, Context, _mockConsumerLogger.Object);
        _outputConsumer = new ProductionOutputEventConsumer(_service, NullLogger<ProductionOutputEventConsumer>.Instance);
    }

    [TearDown]
    public override void TearDown()
    {
        _consumeScopeProvider.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// Builds a Moq-wrapped <see cref="ConsumeContext{T}"/> that exposes the in-test
    /// service provider via the standard MassTransit payload contract so that
    /// <see cref="InboundCorrelationFilter{T}"/> can resolve the mutable accessor.
    /// </summary>
    private Mock<ConsumeContext<T>> BuildContext<T>(T message) where T : class
    {
        Mock<ConsumeContext<T>> mockContext = new();
        mockContext.Setup(c => c.Message).Returns(message);
        mockContext.Setup(c => c.CancellationToken).Returns(CancellationToken.None);

        IServiceProvider? provider = _consumeScopeProvider;
        mockContext
            .Setup(c => c.TryGetPayload(out provider))
            .Returns(true);

        return mockContext;
    }

    /// <summary>
    /// Pipe wrapper that invokes the supplied consumer when the filter chain forwards.
    /// </summary>
    private sealed class ConsumerInvocationPipe<T, TConsumer> : IPipe<ConsumeContext<T>>
        where T : class
        where TConsumer : IConsumer<T>
    {
        private readonly TConsumer _consumer;

        /// <summary>
        /// Initializes a new instance wrapping the given consumer.
        /// </summary>
        public ConsumerInvocationPipe(TConsumer consumer)
        {
            _consumer = consumer;
        }

        /// <inheritdoc />
        public Task Send(ConsumeContext<T> context)
        {
            return _consumer.Consume(context);
        }

        /// <inheritdoc />
        public void Probe(ProbeContext context)
        {
        }
    }

    /// <summary>
    /// Runs the filter + consumer pipeline for a <see cref="MaterialConsumedEvent"/>.
    /// </summary>
    private async Task RunMaterialConsumedPipelineAsync(MaterialConsumedEvent evt)
    {
        InboundCorrelationFilter<MaterialConsumedEvent> filter = new();
        Mock<ConsumeContext<MaterialConsumedEvent>> mockContext = BuildContext(evt);
        ConsumerInvocationPipe<MaterialConsumedEvent, MaterialConsumedEventConsumer> next =
            new(_consumptionConsumer);
        await filter.Send(mockContext.Object, next).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs the filter + consumer pipeline for a <see cref="ProductionOutputEvent"/>.
    /// </summary>
    private async Task RunProductionOutputPipelineAsync(ProductionOutputEvent evt)
    {
        InboundCorrelationFilter<ProductionOutputEvent> filter = new();
        Mock<ConsumeContext<ProductionOutputEvent>> mockContext = BuildContext(evt);
        ConsumerInvocationPipe<ProductionOutputEvent, ProductionOutputEventConsumer> next =
            new(_outputConsumer);
        await filter.Send(mockContext.Object, next).ConfigureAwait(false);
    }

    [Test]
    public async Task ProductionConsumption_PropagatesCorrelationIdToDownstreamEvents()
    {
        // Arrange — Covers CHG-ENH-008 §2.1 Rules B1-B5 (filter sets the mutable accessor; downstream events published from the consume scope carry the inbound CorrelationId).
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 100m).ConfigureAwait(false);

        MaterialConsumedEvent evt = new()
        {
            ProductionOrderId = 1,
            ProductionOrderNumber = "MO-20260523-0010",
            MaterialConsumptionId = 1010,
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 5m,
            ConsumedByUserId = 99,
            ConsumedAtUtc = DateTime.UtcNow,
            CorrelationId = "test-corr-xyz"
        };

        // Act
        await RunMaterialConsumedPipelineAsync(evt).ConfigureAwait(false);

        // Assert
        StockMovementRecordedEvent? movementEvent = _capturedPublishedEvents
            .OfType<StockMovementRecordedEvent>()
            .SingleOrDefault();
        InventoryEventOccurredEvent? inventoryEvent = _capturedPublishedEvents
            .OfType<InventoryEventOccurredEvent>()
            .SingleOrDefault();

        using (new FluentAssertions.Execution.AssertionScope())
        {
            movementEvent.Should().NotBeNull();
            movementEvent!.CorrelationId.Should().Be("test-corr-xyz");
            inventoryEvent.Should().NotBeNull();
            inventoryEvent!.CorrelationId.Should().Be("test-corr-xyz");
        }
    }

    [Test]
    public async Task ProductionOutput_PropagatesCorrelationIdToDownstreamEvents()
    {
        // Arrange — Covers CHG-ENH-008 §2.1 Rules B1-B5 for the output path (filter applies open-generically; output's downstream events also carry the inbound CorrelationId).
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 0m).ConfigureAwait(false);

        ProductionOutputEvent evt = new()
        {
            ProductionOrderId = 1,
            ProductionOrderNumber = "MO-20260523-0011",
            ProductionOutputId = 2020,
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 25m,
            ProducedByUserId = 33,
            ProducedAtUtc = DateTime.UtcNow,
            CorrelationId = "test-corr-output"
        };

        // Act
        await RunProductionOutputPipelineAsync(evt).ConfigureAwait(false);

        // Assert
        StockMovementRecordedEvent? movementEvent = _capturedPublishedEvents
            .OfType<StockMovementRecordedEvent>()
            .SingleOrDefault();
        InventoryEventOccurredEvent? inventoryEvent = _capturedPublishedEvents
            .OfType<InventoryEventOccurredEvent>()
            .SingleOrDefault();

        using (new FluentAssertions.Execution.AssertionScope())
        {
            movementEvent.Should().NotBeNull();
            movementEvent!.CorrelationId.Should().Be("test-corr-output");
            inventoryEvent.Should().NotBeNull();
            inventoryEvent!.CorrelationId.Should().Be("test-corr-output");
        }
    }

    [Test]
    public async Task EventWithNullCorrelationId_DownstreamEventsAlsoNull()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B11 (filter no-ops on null inbound CorrelationId; the composite accessor falls back to HttpContext which is also null in a consume scope, so downstream events carry null without exception).
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 100m).ConfigureAwait(false);

        MaterialConsumedEvent evt = new()
        {
            ProductionOrderId = 1,
            ProductionOrderNumber = "MO-20260523-0012",
            MaterialConsumptionId = 1212,
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 1m,
            ConsumedByUserId = 99,
            ConsumedAtUtc = DateTime.UtcNow,
            CorrelationId = null
        };

        // Act
        Func<Task> act = async () => await RunMaterialConsumedPipelineAsync(evt).ConfigureAwait(false);

        // Assert
        await act.Should().NotThrowAsync().ConfigureAwait(false);
        StockMovementRecordedEvent? movementEvent = _capturedPublishedEvents
            .OfType<StockMovementRecordedEvent>()
            .SingleOrDefault();
        InventoryEventOccurredEvent? inventoryEvent = _capturedPublishedEvents
            .OfType<InventoryEventOccurredEvent>()
            .SingleOrDefault();

        using (new FluentAssertions.Execution.AssertionScope())
        {
            movementEvent.Should().NotBeNull();
            movementEvent!.CorrelationId.Should().BeNull();
            inventoryEvent.Should().NotBeNull();
            inventoryEvent!.CorrelationId.Should().BeNull();
        }
    }

    [Test]
    public async Task ProductionConsumption_DrivesOnHandNegative_LogsWarning()
    {
        // Arrange — Covers CHG-ENH-008 §2.2 Rules B6-B8 / §4 E6 (the full real-service path: when the inbound consumption drives QuantityOnHand below zero, exactly one structured Warning is emitted that matches the E6 template).
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 5m).ConfigureAwait(false);

        MaterialConsumedEvent evt = new()
        {
            ProductionOrderId = 1,
            ProductionOrderNumber = "MO-20260523-0013",
            MaterialConsumptionId = 1313,
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 10m,
            ConsumedByUserId = 99,
            ConsumedAtUtc = DateTime.UtcNow,
            CorrelationId = "corr-neg"
        };

        // Act
        await RunMaterialConsumedPipelineAsync(evt).ConfigureAwait(false);

        // Assert
        StockLevel? stockLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id)
            .ConfigureAwait(false);

        using (new FluentAssertions.Execution.AssertionScope())
        {
            stockLevel.Should().NotBeNull();
            stockLevel!.QuantityOnHand.Should().Be(-5m);
        }

        _mockConsumerLogger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) =>
                    StateContainsKey(state, "ProductId")
                    && StateContainsKey(state, "QuantityOnHand")
                    && StateContainsKey(state, "CorrelationId")
                    && StateOriginalFormat(state).Contains("Negative on-hand detected after MaterialConsumedEvent")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    /// <summary>
    /// Returns whether the structured-log state object exposes the named property.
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
    /// Returns the original templated format string carried under <c>{OriginalFormat}</c>.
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
    public async Task ProductionConsumption_ExactlyConsumesAllOnHand_NoWarning()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B13 (QuantityOnHand exactly zero after consumption MUST NOT emit the warning).
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, quantityOnHand: 10m).ConfigureAwait(false);

        MaterialConsumedEvent evt = new()
        {
            ProductionOrderId = 1,
            ProductionOrderNumber = "MO-20260523-0014",
            MaterialConsumptionId = 1414,
            ProductId = product.Id,
            WarehouseId = warehouse.Id,
            Quantity = 10m,
            ConsumedByUserId = 99,
            ConsumedAtUtc = DateTime.UtcNow,
            CorrelationId = "corr-zero"
        };

        // Act
        await RunMaterialConsumedPipelineAsync(evt).ConfigureAwait(false);

        // Assert
        StockLevel? stockLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id)
            .ConfigureAwait(false);

        using (new FluentAssertions.Execution.AssertionScope())
        {
            stockLevel.Should().NotBeNull();
            stockLevel!.QuantityOnHand.Should().Be(0m);
        }

        _mockConsumerLogger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Never);
    }
}
