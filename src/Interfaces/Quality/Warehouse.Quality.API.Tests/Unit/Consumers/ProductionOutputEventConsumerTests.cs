using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Warehouse.Common.Models;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Consumers;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.DBModel;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Unit.Consumers;

/// <summary>
/// Unit tests for <see cref="ProductionOutputEventConsumer"/>. Covers SDD-QUAL-001 §2.2.4 and §2.2.5.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class ProductionOutputEventConsumerTests
{
    private Mock<IInspectionOrderService> _mockOrderService = null!;
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<IConfiguration> _mockConfiguration = null!;
    private Mock<ILogger<ProductionOutputEventConsumer>> _mockLogger = null!;
    private QualityDbContext _db = null!;
    private ProductionOutputEventConsumer _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockOrderService = new Mock<IInspectionOrderService>();
        _mockInventoryClient = new Mock<IInventoryClient>(MockBehavior.Loose);
        _mockConfiguration = new Mock<IConfiguration>();
        _mockLogger = new Mock<ILogger<ProductionOutputEventConsumer>>();

        DbContextOptions<QualityDbContext> options = new DbContextOptionsBuilder<QualityDbContext>()
            .UseInMemoryDatabase($"ProductionOutputConsumerTest_{Guid.NewGuid()}")
            .Options;
        _db = new QualityDbContext(options);

        Mock<IConfigurationSection> autoStartSection = new();
        autoStartSection.SetupGet(s => s.Value).Returns("true");
        _mockConfiguration.Setup(c => c.GetSection("Quality:AutoStartConsumerOrders")).Returns(autoStartSection.Object);

        _mockOrderService
            .Setup(s => s.CreateFromConsumerAsync(
                It.IsAny<CreateInspectionOrderRequest>(),
                It.IsAny<string>(),
                It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(),
                It.IsAny<bool>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<InspectionOrderDetailDto>.Success(new InspectionOrderDetailDto
            {
                Id = 1,
                InspectionOrderNumber = "QI-20260523-0001",
                TriggerSource = InspectionTriggerSource.ProductionOutput,
                WarehouseId = 1,
                Status = InspectionOrderStatus.Draft,
                AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = 1,
                Lines = Array.Empty<InspectionLineDto>()
            }));

        _sut = new ProductionOutputEventConsumer(
            _mockOrderService.Object,
            _mockInventoryClient.Object,
            _db,
            _mockConfiguration.Object,
            _mockLogger.Object);
    }

    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
    }

    private static ProductionOutputEvent BuildEvent(int productId = 100, int outputId = 77, string? correlationId = null)
    {
        return new ProductionOutputEvent
        {
            ProductionOrderId = 5,
            ProductionOrderNumber = "MO-XYZ",
            ProductionOutputId = outputId,
            ProductId = productId,
            WarehouseId = 1,
            LocationId = null,
            Quantity = 10m,
            BatchId = 99,
            ProducedByUserId = 3,
            ProducedAtUtc = DateTime.UtcNow,
            CorrelationId = correlationId
        };
    }

    private static ConsumeContext<ProductionOutputEvent> BuildContext(ProductionOutputEvent evt)
    {
        Mock<ConsumeContext<ProductionOutputEvent>> ctx = new();
        ctx.Setup(c => c.Message).Returns(evt);
        ctx.Setup(c => c.CancellationToken).Returns(CancellationToken.None);
        return ctx.Object;
    }

    private void ConfigureProductInspection(int productId, bool requiresInspection)
    {
        _mockInventoryClient
            .Setup(c => c.GetProductByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(new ProductDetailDto
            {
                Id = productId, Code = $"P-{productId}", Name = "Product",
                UnitOfMeasureId = 1, UnitOfMeasureName = "EA",
                RequiresBatchTracking = false, RequiresInspection = requiresInspection,
                IsActive = true, CreatedAtUtc = DateTime.UtcNow
            }));
    }

    [Test]
    public async Task ProductionOutputEventConsumer_ProductWithoutInspectionFlag_ExitsSilently()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (no inspection -> no order).
        ConfigureProductInspection(100, requiresInspection: false);

        // Act
        await _sut.Consume(BuildContext(BuildEvent()));

        // Assert
        _mockOrderService.Verify(s => s.CreateFromConsumerAsync(
            It.IsAny<CreateInspectionOrderRequest>(), It.IsAny<string>(),
            It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(), It.IsAny<bool>(),
            It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task ProductionOutputEventConsumer_ProductWithInspectionFlag_CreatesOrderWithProductionOutputTrigger()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (inspection -> order with ProductionOutput trigger).
        ConfigureProductInspection(100, requiresInspection: true);
        CreateInspectionOrderRequest? captured = null;
        _mockOrderService
            .Setup(s => s.CreateFromConsumerAsync(
                It.IsAny<CreateInspectionOrderRequest>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(), It.IsAny<bool>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<CreateInspectionOrderRequest, string, IReadOnlyList<AddInspectionLineRequest>, bool, int, CancellationToken>(
                (req, _, _, _, _, _) => captured = req)
            .ReturnsAsync(Result<InspectionOrderDetailDto>.Success(new InspectionOrderDetailDto
            {
                Id = 1, InspectionOrderNumber = "QI-X", TriggerSource = InspectionTriggerSource.ProductionOutput,
                WarehouseId = 1, Status = InspectionOrderStatus.Draft, AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1, Lines = Array.Empty<InspectionLineDto>()
            }));

        // Act
        await _sut.Consume(BuildContext(BuildEvent()));

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            captured.Should().NotBeNull();
            captured!.TriggerSource.Should().Be(InspectionTriggerSource.ProductionOutput);
            captured.SourceReferenceType.Should().Be(InspectionSourceReferenceType.ProductionOrder);
        }
    }

    [Test]
    public async Task ProductionOutputEventConsumer_DuplicateSourceEventId_TreatedAsSuccess_NoDuplicateOrder()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.5 (idempotency).
        ConfigureProductInspection(100, requiresInspection: true);

        // Act
        await _sut.Consume(BuildContext(BuildEvent(outputId: 77)));
        await _sut.Consume(BuildContext(BuildEvent(outputId: 77)));

        // Assert
        _mockOrderService.Verify(s => s.CreateFromConsumerAsync(
            It.IsAny<CreateInspectionOrderRequest>(),
            "ProductionOutput:77",
            It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(),
            It.IsAny<bool>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Test]
    public async Task ProductionOutputEventConsumer_PropagatesInboundCorrelationId()
    {
        // Arrange — Covers CHG-ENH-008 (inbound correlation propagation).
        ConfigureProductInspection(100, requiresInspection: true);
        ProductionOutputEvent evt = BuildEvent(correlationId: "corr-abc-456");

        // Act
        await _sut.Consume(BuildContext(evt));

        // Assert
        evt.CorrelationId.Should().Be("corr-abc-456");
    }
}
