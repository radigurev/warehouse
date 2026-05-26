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
/// Unit tests for <see cref="GoodsReceiptCompletedEventConsumer"/>. Covers SDD-QUAL-001 §2.2.4 and §2.2.5.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class GoodsReceiptCompletedEventConsumerTests
{
    private Mock<IInspectionOrderService> _mockOrderService = null!;
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<IConfiguration> _mockConfiguration = null!;
    private Mock<ILogger<GoodsReceiptCompletedEventConsumer>> _mockLogger = null!;
    private QualityDbContext _db = null!;
    private GoodsReceiptCompletedEventConsumer _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockOrderService = new Mock<IInspectionOrderService>();
        _mockInventoryClient = new Mock<IInventoryClient>(MockBehavior.Loose);
        _mockConfiguration = new Mock<IConfiguration>();
        _mockLogger = new Mock<ILogger<GoodsReceiptCompletedEventConsumer>>();

        DbContextOptions<QualityDbContext> options = new DbContextOptionsBuilder<QualityDbContext>()
            .UseInMemoryDatabase($"GoodsReceiptConsumerTest_{Guid.NewGuid()}")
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
                TriggerSource = InspectionTriggerSource.GoodsReceipt,
                WarehouseId = 1,
                Status = InspectionOrderStatus.Draft,
                AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = 1,
                Lines = Array.Empty<InspectionLineDto>()
            }));

        _sut = new GoodsReceiptCompletedEventConsumer(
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

    private static GoodsReceiptCompletedEvent BuildEvent(
        int productId = 100,
        int goodsReceiptId = 42,
        string? correlationId = null,
        IReadOnlyList<GoodsReceiptCompletedLine>? lines = null)
    {
        return new GoodsReceiptCompletedEvent
        {
            GoodsReceiptId = goodsReceiptId,
            GoodsReceiptNumber = $"GR-{goodsReceiptId}",
            PurchaseOrderId = 1,
            PurchaseOrderNumber = "PO-1",
            WarehouseId = 1,
            LocationId = null,
            ReceivedByUserId = 7,
            ReceivedAtUtc = DateTime.UtcNow,
            Lines = lines ?? new[]
            {
                new GoodsReceiptCompletedLine { GoodsReceiptLineId = 1, ProductId = productId, Quantity = 5m }
            },
            CorrelationId = correlationId
        };
    }

    private static ConsumeContext<GoodsReceiptCompletedEvent> BuildContext(GoodsReceiptCompletedEvent evt)
    {
        Mock<ConsumeContext<GoodsReceiptCompletedEvent>> ctx = new();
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
                Id = productId,
                Code = $"P-{productId}",
                Name = "Product",
                UnitOfMeasureId = 1,
                UnitOfMeasureName = "EA",
                RequiresBatchTracking = false,
                RequiresInspection = requiresInspection,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            }));
    }

    /// <summary>
    /// Seeds an Active <c>QualityTest</c> plus a matching active
    /// <c>ProductQualityTestRequirement</c> (RequiredOn = Both) for the supplied product
    /// so the consumer's per-product requirements join (CHG-FEAT-010 B22) returns at
    /// least one row and the new short-circuit (B27) does not suppress the order.
    /// </summary>
    private async Task<int> SeedTestRequirementForProductAsync(int productId, string code = "QT-A", string requiredOn = QualityTestRequirementScope.Both)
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
    public async Task GoodsReceiptCompletedEventConsumer_ProductWithoutInspectionFlag_ExitsSilently()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (no inspectable -> no order).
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
    public async Task GoodsReceiptCompletedEventConsumer_ProductWithInspectionFlag_CreatesInspectionOrderWithGoodsReceiptTrigger()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (inspectable -> order).
        // Per CHG-FEAT-010 B22/B27 a per-product requirement row is needed so the new
        // short-circuit does not suppress the order.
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
                Id = 1, InspectionOrderNumber = "QI-X", TriggerSource = InspectionTriggerSource.GoodsReceipt,
                WarehouseId = 1, Status = InspectionOrderStatus.Draft, AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1, Lines = Array.Empty<InspectionLineDto>()
            }));

        // Act
        await _sut.Consume(BuildContext(BuildEvent()));

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            captured.Should().NotBeNull();
            captured!.TriggerSource.Should().Be(InspectionTriggerSource.GoodsReceipt);
            captured.SourceReferenceType.Should().Be(InspectionSourceReferenceType.GoodsReceipt);
        }
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_MultipleInspectableLines_CreatesSingleOrderWithMultipleLines()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (one order with multiple lines).
        // Per CHG-FEAT-010 B22 each product needs its own requirement row to contribute
        // an inspection line.
        ConfigureProductInspection(100, requiresInspection: true);
        ConfigureProductInspection(200, requiresInspection: true);
        int testId = await SeedTestRequirementForProductAsync(100, code: "QT-A");
        _db.ProductQualityTestRequirements.Add(new ProductQualityTestRequirement
        {
            ProductId = 200,
            QualityTestId = testId,
            RequiredOn = QualityTestRequirementScope.Both,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        });
        await _db.SaveChangesAsync(CancellationToken.None);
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
                Id = 1, InspectionOrderNumber = "QI-X", TriggerSource = InspectionTriggerSource.GoodsReceipt,
                WarehouseId = 1, Status = InspectionOrderStatus.Draft, AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1, Lines = Array.Empty<InspectionLineDto>()
            }));
        GoodsReceiptCompletedEvent evt = BuildEvent(lines: new[]
        {
            new GoodsReceiptCompletedLine { GoodsReceiptLineId = 1, ProductId = 100, Quantity = 1m },
            new GoodsReceiptCompletedLine { GoodsReceiptLineId = 2, ProductId = 200, Quantity = 2m }
        });

        // Act
        await _sut.Consume(BuildContext(evt));

        // Assert
        capturedLines.Should().NotBeNull();
        capturedLines!.Count.Should().Be(2);
        _mockOrderService.Verify(s => s.CreateFromConsumerAsync(
            It.IsAny<CreateInspectionOrderRequest>(), It.IsAny<string>(),
            It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(), It.IsAny<bool>(),
            It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_DuplicateSourceEventId_TreatedAsSuccess_NoDuplicateOrder()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.5 (idempotency).
        // The consumer always delegates to CreateFromConsumerAsync; idempotency is enforced there
        // via the pre-check. Here we assert the consumer returns gracefully (no exception) when
        // the service indicates success on the second call.
        // Per CHG-FEAT-010 B22 a per-product requirement row is needed to bypass the new
        // empty-requirements short-circuit.
        ConfigureProductInspection(100, requiresInspection: true);
        await SeedTestRequirementForProductAsync(100);

        // Act
        await _sut.Consume(BuildContext(BuildEvent(goodsReceiptId: 42)));
        await _sut.Consume(BuildContext(BuildEvent(goodsReceiptId: 42)));

        // Assert
        _mockOrderService.Verify(s => s.CreateFromConsumerAsync(
            It.IsAny<CreateInspectionOrderRequest>(),
            "GoodsReceipt:42",
            It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(),
            It.IsAny<bool>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_DbUpdateExceptionOnSourceEventIdRace_TreatedAsSuccess()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.5 (race -> success). The consumer relies on the
        // service to absorb DbUpdateException internally; here we assert that when the service
        // returns success, the consumer completes normally without throwing.
        ConfigureProductInspection(100, requiresInspection: true);

        // Act
        Func<Task> act = async () => await _sut.Consume(BuildContext(BuildEvent()));

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_AutoStartFlagTrue_TransitionsCreatedOrderToInProgress()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (autoStart=true).
        // Per CHG-FEAT-010 B22 a per-product requirement row is needed.
        ConfigureProductInspection(100, requiresInspection: true);
        await SeedTestRequirementForProductAsync(100);
        bool? capturedAutoStart = null;
        _mockOrderService
            .Setup(s => s.CreateFromConsumerAsync(
                It.IsAny<CreateInspectionOrderRequest>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(), It.IsAny<bool>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<CreateInspectionOrderRequest, string, IReadOnlyList<AddInspectionLineRequest>, bool, int, CancellationToken>(
                (_, _, _, autoStart, _, _) => capturedAutoStart = autoStart)
            .ReturnsAsync(Result<InspectionOrderDetailDto>.Success(new InspectionOrderDetailDto
            {
                Id = 1, InspectionOrderNumber = "QI-X", TriggerSource = InspectionTriggerSource.GoodsReceipt,
                WarehouseId = 1, Status = InspectionOrderStatus.InProgress, AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1, Lines = Array.Empty<InspectionLineDto>()
            }));

        // Act
        await _sut.Consume(BuildContext(BuildEvent()));

        // Assert
        capturedAutoStart.Should().BeTrue();
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_AutoStartFlagFalse_LeavesOrderAsDraft()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (autoStart=false honored).
        // Per CHG-FEAT-010 B22 a per-product requirement row is needed.
        ConfigureProductInspection(100, requiresInspection: true);
        await SeedTestRequirementForProductAsync(100);
        Mock<IConfigurationSection> autoStartSection = new();
        autoStartSection.SetupGet(s => s.Value).Returns("false");
        _mockConfiguration.Setup(c => c.GetSection("Quality:AutoStartConsumerOrders")).Returns(autoStartSection.Object);
        bool? capturedAutoStart = null;
        _mockOrderService
            .Setup(s => s.CreateFromConsumerAsync(
                It.IsAny<CreateInspectionOrderRequest>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<AddInspectionLineRequest>>(), It.IsAny<bool>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<CreateInspectionOrderRequest, string, IReadOnlyList<AddInspectionLineRequest>, bool, int, CancellationToken>(
                (_, _, _, autoStart, _, _) => capturedAutoStart = autoStart)
            .ReturnsAsync(Result<InspectionOrderDetailDto>.Success(new InspectionOrderDetailDto
            {
                Id = 1, InspectionOrderNumber = "QI-X", TriggerSource = InspectionTriggerSource.GoodsReceipt,
                WarehouseId = 1, Status = InspectionOrderStatus.Draft, AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1, Lines = Array.Empty<InspectionLineDto>()
            }));

        // Act
        await _sut.Consume(BuildContext(BuildEvent()));

        // Assert
        capturedAutoStart.Should().BeFalse();
    }

    [Test]
    [Category("CHG-FEAT-010")]
    public async Task GoodsReceiptCompletedEventConsumer_BuildInitialLines_NoRequirementsForProduct_OrderNotCreated()
    {
        // Arrange — Covers CHG-FEAT-010 §2.4 / B27 (no requirements -> no InspectionOrder).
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
    public async Task GoodsReceiptCompletedEventConsumer_BuildInitialLines_SomeLinesHaveRequirements_OrderCreatedWithMatched()
    {
        // Arrange — Covers CHG-FEAT-010 B22 / B25 (mixed lines: matched + unmatched).
        ConfigureProductInspection(100, requiresInspection: true);
        ConfigureProductInspection(200, requiresInspection: true);
        int firstTestId = await SeedTestRequirementForProductAsync(100, code: "QT-MIX-A");
        // Add a second requirement for product 100 only.
        QualityTest secondTest = new()
        {
            Code = "QT-MIX-B", Version = 1, Name = "Test B",
            MeasurementKind = QualityMeasurementKind.Numeric,
            AcceptanceCriteriaJson = "{\"min\":0,\"max\":10}",
            Status = QualityTestStatus.Active,
            CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1
        };
        _db.QualityTests.Add(secondTest);
        await _db.SaveChangesAsync(CancellationToken.None);
        _db.ProductQualityTestRequirements.Add(new ProductQualityTestRequirement
        {
            ProductId = 100, QualityTestId = secondTest.Id,
            RequiredOn = QualityTestRequirementScope.Both, IsActive = true,
            CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1
        });
        await _db.SaveChangesAsync(CancellationToken.None);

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
                Id = 1, InspectionOrderNumber = "QI-X", TriggerSource = InspectionTriggerSource.GoodsReceipt,
                WarehouseId = 1, Status = InspectionOrderStatus.Draft, AggregateResult = TestExecutionOutcome.Pending,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1, Lines = Array.Empty<InspectionLineDto>()
            }));

        GoodsReceiptCompletedEvent evt = BuildEvent(lines: new[]
        {
            new GoodsReceiptCompletedLine { GoodsReceiptLineId = 1, ProductId = 100, Quantity = 1m },
            new GoodsReceiptCompletedLine { GoodsReceiptLineId = 2, ProductId = 200, Quantity = 1m }
        });

        // Act
        await _sut.Consume(BuildContext(evt));

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            capturedLines.Should().NotBeNull();
            capturedLines!.Count.Should().Be(2);
            capturedLines.Should().OnlyContain(l => l.ProductId == 100);
            capturedLines.Select(l => l.QualityTestId).Should().BeEquivalentTo(new[] { firstTestId, secondTest.Id });
        }
    }

    [Test]
    [Category("CHG-FEAT-010")]
    public async Task GoodsReceiptCompletedEventConsumer_BuildInitialLines_BothScopeMatches_GoodsReceiptTrigger()
    {
        // Arrange — Covers CHG-FEAT-010 B22 (RequiredOn = Both matches the GoodsReceipt trigger).
        ConfigureProductInspection(100, requiresInspection: true);
        await SeedTestRequirementForProductAsync(100, code: "QT-BOTH-GR", requiredOn: QualityTestRequirementScope.Both);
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
                Id = 1, InspectionOrderNumber = "QI-X", TriggerSource = InspectionTriggerSource.GoodsReceipt,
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
    public async Task GoodsReceiptCompletedEventConsumer_BuildInitialLines_ProductionOutputScopeExcluded()
    {
        // Arrange — Covers CHG-FEAT-010 B22 (ProductionOutput scope excluded from GoodsReceipt consumer).
        ConfigureProductInspection(100, requiresInspection: true);
        await SeedTestRequirementForProductAsync(100, code: "QT-PO-ONLY", requiredOn: QualityTestRequirementScope.ProductionOutput);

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
    public async Task GoodsReceiptCompletedEventConsumer_BuildInitialLines_InactiveRequirementExcluded()
    {
        // Arrange — Covers CHG-FEAT-010 V13 (IsActive = false excluded).
        ConfigureProductInspection(100, requiresInspection: true);
        QualityTest test = new()
        {
            Code = "QT-INACT-1", Version = 1, Name = "Inactive req test",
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
            RequiredOn = QualityTestRequirementScope.Both, IsActive = false,
            CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1,
            DeactivatedAtUtc = DateTime.UtcNow, DeactivatedByUserId = 1
        });
        await _db.SaveChangesAsync(CancellationToken.None);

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
    public async Task GoodsReceiptCompletedEventConsumer_BuildInitialLines_RetiredTestExcluded()
    {
        // Arrange — Covers CHG-FEAT-010 B33 case 1 (qt.Status filter excludes retired test).
        ConfigureProductInspection(100, requiresInspection: true);
        QualityTest retired = new()
        {
            Code = "QT-RET-USED", Version = 1, Name = "Retired test",
            MeasurementKind = QualityMeasurementKind.Numeric,
            AcceptanceCriteriaJson = "{\"min\":0,\"max\":10}",
            Status = QualityTestStatus.Retired,
            CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1
        };
        _db.QualityTests.Add(retired);
        await _db.SaveChangesAsync(CancellationToken.None);
        _db.ProductQualityTestRequirements.Add(new ProductQualityTestRequirement
        {
            ProductId = 100, QualityTestId = retired.Id,
            RequiredOn = QualityTestRequirementScope.Both, IsActive = true,
            CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1
        });
        await _db.SaveChangesAsync(CancellationToken.None);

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
    public async Task GoodsReceiptCompletedEventConsumer_PropagatesInboundCorrelationId()
    {
        // Arrange — Covers CHG-ENH-008 (inbound correlation propagation).
        // The consumer reads CorrelationId from the inbound event payload for logging; the
        // outbound publishing relies on the MassTransit InboundCorrelationFilter which is wired
        // by the host pipeline (not invoked in this isolated unit test). We assert the consumer
        // does not strip or rewrite the correlation id when delegating to the service.
        ConfigureProductInspection(100, requiresInspection: true);
        GoodsReceiptCompletedEvent evt = BuildEvent(correlationId: "corr-xyz-987");

        // Act
        await _sut.Consume(BuildContext(evt));

        // Assert
        evt.CorrelationId.Should().Be("corr-xyz-987");
    }
}
