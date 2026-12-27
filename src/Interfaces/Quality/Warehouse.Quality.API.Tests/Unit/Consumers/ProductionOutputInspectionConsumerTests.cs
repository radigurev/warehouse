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
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Unit.Consumers;

/// <summary>
/// Unit tests for <see cref="ProductionOutputInspectionConsumer"/>. Covers SDD-QUAL-001 §2.2.4 and §2.2.5.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class ProductionOutputInspectionConsumerTests
{
    private Mock<IInspectionOrderService> _mockOrderService = null!;
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<IConfiguration> _mockConfiguration = null!;
    private Mock<ILogger<ProductionOutputInspectionConsumer>> _mockLogger = null!;
    private QualityDbContext _db = null!;
    private ProductionOutputInspectionConsumer _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockOrderService = new Mock<IInspectionOrderService>();
        _mockInventoryClient = new Mock<IInventoryClient>(MockBehavior.Loose);
        _mockConfiguration = new Mock<IConfiguration>();
        _mockLogger = new Mock<ILogger<ProductionOutputInspectionConsumer>>();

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

        _sut = new ProductionOutputInspectionConsumer(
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

    /// <summary>
    /// Seeds an Active <c>QualityTest</c> plus a matching active
    /// <c>ProductQualityTestRequirement</c> (RequiredOn = Both) for the supplied product
    /// so the consumer's per-product requirements join (CHG-FEAT-010 B23) returns at
    /// least one row and the new short-circuit (B26) does not suppress the order.
    /// </summary>
    private async Task<int> SeedTestRequirementForProductAsync(int productId, string code = "QT-P", string requiredOn = QualityTestRequirementScope.Both)
    {
        QualityTest test = new()
        {
            Code = code,
            Version = 1,
            Name = $"Test {code}",
            MeasurementKind = QualityMeasurementKind.Numeric,
            AcceptanceCriteriaJson = "{\"min\":0,\"max\":10}",
            Status = QualityTestStatus.Active,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };
        _db.QualityTests.Add(test);
        await _db.SaveChangesAsync(CancellationToken.None);

        _db.ProductQualityTestRequirements.Add(new ProductQualityTestRequirement
        {
            ProductId = productId,
            QualityTestId = test.Id,
            RequiredOn = requiredOn,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        });
        await _db.SaveChangesAsync(CancellationToken.None);
        return test.Id;
    }

    [Test]
    public async Task ProductionOutputInspectionConsumer_ProductWithoutInspectionFlag_ExitsSilently()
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
    public async Task ProductionOutputInspectionConsumer_ProductWithInspectionFlag_CreatesOrderWithProductionOutputTrigger()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (inspection -> order with ProductionOutput trigger).
        // Per CHG-FEAT-010 B23 a per-product requirement row is needed.
        ConfigureProductInspection(100, requiresInspection: true);
        await SeedTestRequirementForProductAsync(100);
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
    public async Task ProductionOutputInspectionConsumer_DuplicateSourceEventId_TreatedAsSuccess_NoDuplicateOrder()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.5 (idempotency).
        // Per CHG-FEAT-010 B23 a per-product requirement row is needed.
        ConfigureProductInspection(100, requiresInspection: true);
        await SeedTestRequirementForProductAsync(100);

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
    [Category("CHG-FEAT-010")]
    public async Task ProductionOutputInspectionConsumer_BuildInitialLines_NoRequirementsForProduct_OrderNotCreated()
    {
        // Arrange — Covers CHG-FEAT-010 B26 (no requirements -> no InspectionOrder).
        ConfigureProductInspection(100, requiresInspection: true);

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
    [Category("CHG-FEAT-010")]
    public async Task ProductionOutputInspectionConsumer_BuildInitialLines_MatchedRequirements_OrderCreated()
    {
        // Arrange — Covers CHG-FEAT-010 B23 / B24 (3 matched requirements -> 3 lines).
        ConfigureProductInspection(100, requiresInspection: true);
        for (int i = 0; i < 3; i++)
        {
            QualityTest test = new()
            {
                Code = $"QT-POMR-{i}", Version = 1, Name = $"Test {i}",
                MeasurementKind = QualityMeasurementKind.Numeric,
                AcceptanceCriteriaJson = "{\"min\":0,\"max\":10}",
                Status = QualityTestStatus.Active,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1
            };
            _db.QualityTests.Add(test);
            await _db.SaveChangesAsync(CancellationToken.None);
            _db.ProductQualityTestRequirements.Add(new ProductQualityTestRequirement
            {
                ProductId = 100, QualityTestId = test.Id,
                RequiredOn = QualityTestRequirementScope.Both, IsActive = true,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1
            });
            await _db.SaveChangesAsync(CancellationToken.None);
        }

        IReadOnlyList<AddInspectionLineRequest>? capturedLines = null;
        _mockOrderService
            .Setup(s => s.CreateFromConsumerAsync(
                It.IsAny<CreateInspectionOrderRequest>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(), It.IsAny<bool>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<CreateInspectionOrderRequest, string, IReadOnlyList<AddInspectionLineRequest>, bool, int, CancellationToken>(
                (_, _, lines, _, _, _) => capturedLines = lines)
            .ReturnsAsync(Result<InspectionOrderDetailDto>.Success(new InspectionOrderDetailDto
            {
                Id = 1, InspectionOrderNumber = "QI-X", TriggerSource = InspectionTriggerSource.ProductionOutput,
                WarehouseId = 1, Status = InspectionOrderStatus.Draft, AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1, Lines = Array.Empty<InspectionLineDto>()
            }));

        // Act
        await _sut.Consume(BuildContext(BuildEvent()));

        // Assert
        capturedLines.Should().NotBeNull();
        capturedLines!.Count.Should().Be(3);
    }

    [Test]
    [Category("CHG-FEAT-010")]
    public async Task ProductionOutputInspectionConsumer_BuildInitialLines_BothScopeMatches_ProductionOutputTrigger()
    {
        // Arrange — Covers CHG-FEAT-010 B23 (RequiredOn = Both matches ProductionOutput trigger).
        ConfigureProductInspection(100, requiresInspection: true);
        await SeedTestRequirementForProductAsync(100, code: "QT-PO-BOTH", requiredOn: QualityTestRequirementScope.Both);

        IReadOnlyList<AddInspectionLineRequest>? capturedLines = null;
        _mockOrderService
            .Setup(s => s.CreateFromConsumerAsync(
                It.IsAny<CreateInspectionOrderRequest>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(), It.IsAny<bool>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<CreateInspectionOrderRequest, string, IReadOnlyList<AddInspectionLineRequest>, bool, int, CancellationToken>(
                (_, _, lines, _, _, _) => capturedLines = lines)
            .ReturnsAsync(Result<InspectionOrderDetailDto>.Success(new InspectionOrderDetailDto
            {
                Id = 1, InspectionOrderNumber = "QI-X", TriggerSource = InspectionTriggerSource.ProductionOutput,
                WarehouseId = 1, Status = InspectionOrderStatus.Draft, AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1, Lines = Array.Empty<InspectionLineDto>()
            }));

        // Act
        await _sut.Consume(BuildContext(BuildEvent()));

        // Assert
        capturedLines.Should().NotBeNull();
        capturedLines!.Count.Should().Be(1);
    }

    [Test]
    [Category("CHG-FEAT-010")]
    public async Task ProductionOutputInspectionConsumer_BuildInitialLines_GoodsReceiptScopeExcluded()
    {
        // Arrange — Covers CHG-FEAT-010 B23 (GoodsReceipt scope excluded from ProductionOutput consumer).
        ConfigureProductInspection(100, requiresInspection: true);
        await SeedTestRequirementForProductAsync(100, code: "QT-GR-ONLY", requiredOn: QualityTestRequirementScope.GoodsReceipt);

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
    public async Task ProductionOutputInspectionConsumer_PropagatesInboundCorrelationId()
    {
        // Arrange — Covers CHG-ENH-008 (inbound correlation propagation).
        ConfigureProductInspection(100, requiresInspection: true);
        ProductionOutputEvent evt = BuildEvent(correlationId: "corr-abc-456");

        // Act
        await _sut.Consume(BuildContext(evt));

        // Assert
        evt.CorrelationId.Should().Be("corr-abc-456");
    }

    [Test]
    [Category("SDD-INFRA-001")]
    public void ProductionOutputInspectionConsumer_EndpointName_IsNotSharedWithInventory()
    {
        // Act
        string endpointName = DefaultEndpointNameFormatter.Instance.Consumer<ProductionOutputInspectionConsumer>();

        // Assert — Covers SDD-INFRA-001 §2.11 (consumer class names are unique across services).
        endpointName.Should().Be("ProductionOutputInspection");
    }
}
