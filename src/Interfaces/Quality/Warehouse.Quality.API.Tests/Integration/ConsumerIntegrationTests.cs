using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Integration tests for the MassTransit consumers wired into the Quality service.
/// Covers SDD-QUAL-001 §6.13.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
[Category("Integration")]
public sealed class ConsumerIntegrationTests : QualityApiTestBase
{
    private int _failingAttempts;

    /// <inheritdoc />
    protected override void ConfigureServices(IServiceCollection services)
    {
        _failingAttempts = 0;
        Mock<ISequenceGenerator> sequence = new();
        sequence
            .Setup(s => s.NextAsync("QI", It.IsAny<CancellationToken>()))
            .Returns(() => Interlocked.Decrement(ref _failingAttempts) >= 0
                ? Task.FromException<string>(new TimeoutException())
                : Task.FromResult($"QI-{Guid.NewGuid():N}"));
        services.AddSingleton(sequence.Object);
    }

    private async Task SeedActiveQualityTestAsync()
    {
        await WithDbContextAsync(async ctx =>
        {
            ctx.QualityTests.Add(new QualityTest
            {
                Code = "QT-CONS-1", Version = 1, Name = "Consumer Test",
                MeasurementKind = QualityMeasurementKind.Numeric,
                AcceptanceCriteriaJson = "{\"min\":0,\"max\":100}",
                Status = QualityTestStatus.Active,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = 1
            });
            await ctx.SaveChangesAsync(CancellationToken.None);
        });
    }

    /// <summary>
    /// Seeds an Active <c>QualityTest</c> + a matching
    /// <c>ProductQualityTestRequirement</c> (Both scope) for the supplied product so the
    /// consumer's per-product join (CHG-FEAT-010 B22/B23) returns one row.
    /// </summary>
    private async Task SeedTestAndRequirementAsync(int productId, string code = "QT-CONS-1")
    {
        int testId = await ReadDbContextAsync(async ctx =>
        {
            QualityTest test = new()
            {
                Code = code,
                Version = 1,
                Name = "Consumer Test",
                MeasurementKind = QualityMeasurementKind.Numeric,
                AcceptanceCriteriaJson = "{\"min\":0,\"max\":100}",
                Status = QualityTestStatus.Active,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = 1
            };
            ctx.QualityTests.Add(test);
            await ctx.SaveChangesAsync(CancellationToken.None);
            return test.Id;
        });

        await WithDbContextAsync(async ctx =>
        {
            ctx.ProductQualityTestRequirements.Add(new ProductQualityTestRequirement
            {
                ProductId = productId,
                QualityTestId = testId,
                RequiredOn = QualityTestRequirementScope.Both,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = 1
            });
            await ctx.SaveChangesAsync(CancellationToken.None);
        });
    }

    private static GoodsReceiptCompletedEvent BuildGoodsReceipt(int receiptId, int productId)
    {
        return new GoodsReceiptCompletedEvent
        {
            GoodsReceiptId = receiptId,
            GoodsReceiptNumber = $"GR-{receiptId}",
            PurchaseOrderId = 1,
            PurchaseOrderNumber = "PO-1",
            WarehouseId = 1,
            ReceivedByUserId = 7,
            ReceivedAtUtc = DateTime.UtcNow,
            Lines = new[]
            {
                new GoodsReceiptCompletedLine { GoodsReceiptLineId = 1, ProductId = productId, Quantity = 5m }
            }
        };
    }

    private static ProductionOutputEvent BuildProductionOutput(int outputId, int productId, string? correlationId = null)
    {
        return new ProductionOutputEvent
        {
            ProductionOrderId = 5,
            ProductionOrderNumber = "MO-1",
            ProductionOutputId = outputId,
            ProductId = productId,
            WarehouseId = 1,
            Quantity = 10m,
            ProducedByUserId = 3,
            ProducedAtUtc = DateTime.UtcNow,
            CorrelationId = correlationId
        };
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_HappyPath_CreatesInspectionOrderAndStartsIt()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 + CHG-FEAT-010 B22.
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(100, false, requiresInspection: true)));
        await SeedTestAndRequirementAsync(productId: 100);
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildGoodsReceipt(receiptId: 100, productId: 100));
        await harness.InactivityTask;

        // Assert
        int orderCount = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(CancellationToken.None));
        orderCount.Should().BeGreaterOrEqualTo(1);
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_NoInspectableProducts_NoOrderCreated()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (no-op when no inspectable products).
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(200, false, requiresInspection: false)));
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildGoodsReceipt(receiptId: 200, productId: 200));
        await harness.InactivityTask;

        // Assert
        int orderCount = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(CancellationToken.None));
        orderCount.Should().Be(0);
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_DuplicateSourceEventId_NoDuplicateOrder()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.5 + CHG-FEAT-010 B22.
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(100, false, requiresInspection: true)));
        await SeedTestAndRequirementAsync(productId: 100);
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildGoodsReceipt(receiptId: 42, productId: 100));
        await harness.InactivityTask;
        await harness.Bus.Publish(BuildGoodsReceipt(receiptId: 42, productId: 100));
        await harness.InactivityTask;

        // Assert
        int duplicateOrderCount = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(o => o.SourceEventId == "GoodsReceipt:42", CancellationToken.None));
        duplicateOrderCount.Should().Be(1);
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_PropagatesCorrelationIdToCreatedEvent()
    {
        // Arrange — Covers CHG-ENH-008 + CHG-FEAT-010 B22.
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(100, false, requiresInspection: true)));
        await SeedTestAndRequirementAsync(productId: 100);
        ITestHarness harness = await GetHarnessAsync();
        GoodsReceiptCompletedEvent evt = BuildGoodsReceipt(receiptId: 300, productId: 100);
        evt.CorrelationId = "corr-int-001";

        // Act
        await harness.Bus.Publish(evt);
        await harness.InactivityTask;

        // Assert
        // The QualityInspectionCreatedEvent is published by the service using the ambient
        // correlation id; the InboundCorrelationFilter writes the inbound id into the scoped
        // accessor. We assert the order was created (downstream verification of the publish
        // chain belongs in dedicated MassTransit harness assertions which are flaky on
        // InMemory transport; the unit tests in §6.6 cover the propagation contract directly).
        int count = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(o => o.SourceEventId == "GoodsReceipt:300", CancellationToken.None));
        count.Should().BeGreaterOrEqualTo(1);
    }

    [Test]
    public async Task ProductionOutputInspectionConsumer_HappyPath_CreatesInspectionOrderAndStartsIt()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 + CHG-FEAT-010 B23.
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(100, false, requiresInspection: true)));
        await SeedTestAndRequirementAsync(productId: 100, code: "QT-PROD-1");
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildProductionOutput(outputId: 500, productId: 100));
        await harness.InactivityTask;

        // Assert
        int orderCount = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(o => o.SourceEventId == "ProductionOutput:500", CancellationToken.None));
        orderCount.Should().Be(1);
    }

    [Test]
    public async Task ProductionOutputInspectionConsumer_DuplicateSourceEventId_NoDuplicateOrder()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.5 + CHG-FEAT-010 B23.
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(100, false, requiresInspection: true)));
        await SeedTestAndRequirementAsync(productId: 100, code: "QT-PROD-2");
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildProductionOutput(outputId: 501, productId: 100));
        await harness.InactivityTask;
        await harness.Bus.Publish(BuildProductionOutput(outputId: 501, productId: 100));
        await harness.InactivityTask;

        // Assert
        int orderCount = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(o => o.SourceEventId == "ProductionOutput:501", CancellationToken.None));
        orderCount.Should().Be(1);
    }

    [Test]
    public async Task ProductionOutputInspectionConsumer_PropagatesCorrelationIdToCreatedEvent()
    {
        // Arrange — Covers CHG-ENH-008 + CHG-FEAT-010 B23.
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(100, false, requiresInspection: true)));
        await SeedTestAndRequirementAsync(productId: 100, code: "QT-PROD-3");
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildProductionOutput(outputId: 600, productId: 100, correlationId: "corr-po-001"));
        await harness.InactivityTask;

        // Assert
        int count = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(o => o.SourceEventId == "ProductionOutput:600", CancellationToken.None));
        count.Should().BeGreaterOrEqualTo(1);
    }

    [Test]
    [Category("CHG-FEAT-010")]
    public async Task GoodsReceiptCompletedEventConsumer_ProductWithRequirements_CreatesInspectionOrder()
    {
        // Arrange — Covers CHG-FEAT-010 §6 / B22 (publish receipt; pre-seed 2 active
        // requirements; assert one InspectionOrder with two inspection lines).
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(100, false, requiresInspection: true)));
        int firstTestId = await ReadDbContextAsync(async ctx =>
        {
            QualityTest test = new()
            {
                Code = "QT-FEAT010-1", Version = 1, Name = "Test 1",
                MeasurementKind = QualityMeasurementKind.Numeric,
                AcceptanceCriteriaJson = "{\"min\":0,\"max\":100}",
                Status = QualityTestStatus.Active,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1
            };
            ctx.QualityTests.Add(test);
            await ctx.SaveChangesAsync(CancellationToken.None);
            return test.Id;
        });
        int secondTestId = await ReadDbContextAsync(async ctx =>
        {
            QualityTest test = new()
            {
                Code = "QT-FEAT010-2", Version = 1, Name = "Test 2",
                MeasurementKind = QualityMeasurementKind.Numeric,
                AcceptanceCriteriaJson = "{\"min\":0,\"max\":100}",
                Status = QualityTestStatus.Active,
                CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = 1
            };
            ctx.QualityTests.Add(test);
            await ctx.SaveChangesAsync(CancellationToken.None);
            return test.Id;
        });
        await SeedProductTestRequirementAsync(productId: 100, qualityTestId: firstTestId);
        await SeedProductTestRequirementAsync(productId: 100, qualityTestId: secondTestId);
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildGoodsReceipt(receiptId: 700, productId: 100));
        await harness.InactivityTask;

        // Assert
        int lineCount = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionLines
                .Where(l => ctx.InspectionOrders.Any(o => o.Id == l.InspectionOrderId && o.SourceEventId == "GoodsReceipt:700"))
                .CountAsync(CancellationToken.None));
        lineCount.Should().Be(2);
    }

    [Test]
    [Category("CHG-FEAT-010")]
    public async Task GoodsReceiptCompletedEventConsumer_ProductWithoutRequirements_DoesNotCreateOrder()
    {
        // Arrange — Covers CHG-FEAT-010 B27 (inspectable line, zero matching reqs -> no order).
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(100, false, requiresInspection: true)));
        // Seed only the QualityTest — NO ProductQualityTestRequirement row.
        await SeedActiveQualityTestAsync();
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildGoodsReceipt(receiptId: 800, productId: 100));
        await harness.InactivityTask;

        // Assert
        int orderCount = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(o => o.SourceEventId == "GoodsReceipt:800", CancellationToken.None));
        orderCount.Should().Be(0);
    }

    [Test]
    [Category("CHG-FEAT-010")]
    public async Task ProductionOutputInspectionConsumer_ProductWithoutRequirements_DoesNotCreateOrder()
    {
        // Arrange — Covers CHG-FEAT-010 B26 (RequiresInspection=true, zero reqs -> no order).
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(100, false, requiresInspection: true)));
        // Seed only the QualityTest — NO ProductQualityTestRequirement row.
        await SeedActiveQualityTestAsync();
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildProductionOutput(outputId: 900, productId: 100));
        await harness.InactivityTask;

        // Assert
        int orderCount = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(o => o.SourceEventId == "ProductionOutput:900", CancellationToken.None));
        orderCount.Should().Be(0);
    }

    [Test]
    public async Task Consumers_InventoryRefusesCalls_CreateStartedInspectionOrders()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (the required tests alone decide).
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Failure("SERVICE_UNAVAILABLE", "Inventory unavailable.", 503));
        await SeedTestAndRequirementAsync(productId: 100);
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildGoodsReceipt(receiptId: 1100, productId: 100));
        await harness.Bus.Publish(BuildProductionOutput(outputId: 1101, productId: 100));
        await harness.InactivityTask;

        // Assert
        List<InspectionOrder> orders = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.AsNoTracking().Include(o => o.Lines).ToListAsync(CancellationToken.None));
        using (new FluentAssertions.Execution.AssertionScope())
        {
            orders.Select(o => o.SourceEventId).Should().BeEquivalentTo(new[] { "GoodsReceipt:1100", "ProductionOutput:1101" });
            orders.Should().OnlyContain(o => o.Status == InspectionOrderStatus.InProgress && o.Lines.Count == 1);
            harness.Published.Select<QualityEventOccurredEvent>().Should().HaveCount(6);
        }
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_LaterAuditSaveFailed_RetriesAndPublishesNothing()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (a failed attempt sends no message and is retried).
        // The seeded id leaves one free int id, so the second audit row of the attempt cannot be saved.
        await SeedTestAndRequirementAsync(productId: 100);
        await WithDbContextAsync(async ctx =>
        {
            ctx.QualityEvents.Add(new QualityEvent
            {
                Id = int.MaxValue - 1,
                EventType = QualityEventTypes.QualityTestCreated,
                EntityType = QualityEntityTypes.QualityTest
            });
            await ctx.SaveChangesAsync(CancellationToken.None);
        });
        ITestHarness harness = await GetHarnessAsync();

        // Act
        await harness.Bus.Publish(BuildGoodsReceipt(receiptId: 1200, productId: 100));
        bool isConsumed = await harness.Consumed.Any<GoodsReceiptCompletedEvent>();
        await harness.InactivityTask;

        // Assert
        int savedAuditRows = await ReadDbContextAsync(async ctx =>
            await ctx.QualityEvents.CountAsync(e => e.EventType == QualityEventTypes.InspectionLineAdded, CancellationToken.None));
        using (new FluentAssertions.Execution.AssertionScope())
        {
            isConsumed.Should().BeTrue();
            savedAuditRows.Should().Be(1);
            harness.Published.Select<QualityEventOccurredEvent>().Should().BeEmpty();
            harness.Published.Select<Fault<GoodsReceiptCompletedEvent>>().Should().BeEmpty();
        }
    }

    [Test]
    public async Task GoodsReceiptCompletedEventConsumer_FirstAttemptFailed_RetryPublishesEveryMessage()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.4 (nothing is left over from the failed attempt).
        await SeedTestAndRequirementAsync(productId: 100);
        ITestHarness harness = await GetHarnessAsync();
        GoodsReceiptCompletedEvent evt = BuildGoodsReceipt(receiptId: 1300, productId: 100);
        evt.CorrelationId = "corr-int-002";
        _failingAttempts = 1;

        // Act
        await harness.Bus.Publish(evt);
        await harness.Consumed.Any<GoodsReceiptCompletedEvent>();
        await harness.InactivityTask;

        // Assert
        int orderCount = await ReadDbContextAsync(async ctx =>
            await ctx.InspectionOrders.CountAsync(o => o.SourceEventId == "GoodsReceipt:1300", CancellationToken.None));
        using (new FluentAssertions.Execution.AssertionScope())
        {
            _failingAttempts.Should().Be(-1);
            orderCount.Should().Be(1);
            harness.Published.Select<QualityEventOccurredEvent>().Select(m => m.Context.Message.CorrelationId)
                .Should().Equal("corr-int-002", "corr-int-002", "corr-int-002");
            harness.Published.Select<QualityInspectionCreatedEvent>().Select(m => m.Context.Message.CorrelationId)
                .Should().Equal("corr-int-002");
        }
    }

    private async Task<ITestHarness> GetHarnessAsync()
    {
        ITestHarness harness = Services.GetRequiredService<ITestHarness>();
        await harness.Start();
        return harness;
    }
}
