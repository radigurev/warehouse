using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Production.API.Services;
using Warehouse.Production.API.Tests.Fixtures;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for the production event audit log: recording rows and searching with filters.
/// <para>Links to specification SDD-PROD-001 §2.6.</para>
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class ProductionEventServiceTests : ProductionTestBase
{
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private Mock<ILogger<ProductionEventService>> _mockLogger = null!;
    private ProductionEventService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();
        _mockLogger = new Mock<ILogger<ProductionEventService>>();
        _sut = new ProductionEventService(
            Context, Mapper, _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object, _mockLogger.Object);
    }

    [Test]
    public async Task RecordEvent_ValidInput_PersistsProductionEventRow()
    {
        // Arrange
        const string EventType = "ProductionOrderCreated";
        const string EntityType = "ProductionOrder";
        const int EntityId = 42;
        const int UserId = 1;
        const string Payload = "{\"status\":\"Draft\"}";

        // Act
        await _sut.RecordEventAsync(EventType, EntityType, EntityId, UserId, Payload, CancellationToken.None, moNumber: "MO-1").ConfigureAwait(false);

        // Assert
        ProductionEvent? saved = await Context.ProductionEvents.FirstOrDefaultAsync(e => e.EntityId == EntityId).ConfigureAwait(false);
        Assert.That(saved, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(saved!.EventType, Is.EqualTo(EventType));
            Assert.That(saved.EntityType, Is.EqualTo(EntityType));
            Assert.That(saved.Payload, Is.EqualTo(Payload));
            Assert.That(saved.MoNumber, Is.EqualTo("MO-1"));
        });
    }

    [Test]
    public async Task RecordEvent_PublishesProductionEventOccurredEvent_WithCorrelationId()
    {
        // Arrange
        const string CorrelationId = "abc-correlation";
        _mockCorrelationIdAccessor.Setup(a => a.CorrelationId).Returns(CorrelationId);
        ProductionEventOccurredEvent? captured = null;
        _mockPublishEndpoint
            .Setup(p => p.Publish(It.IsAny<ProductionEventOccurredEvent>(), It.IsAny<CancellationToken>()))
            .Callback<ProductionEventOccurredEvent, CancellationToken>((evt, _) => captured = evt)
            .Returns(Task.CompletedTask);

        // Act
        await _sut.RecordEventAsync("ProductionOrderCreated", "ProductionOrder", 42, 1, null, CancellationToken.None).ConfigureAwait(false);

        // Assert
        captured.Should().NotBeNull();
        captured!.CorrelationId.Should().Be(CorrelationId);
        captured.EventType.Should().Be("ProductionOrderCreated");
    }

    [Test]
    public async Task Search_ByEntityType_ReturnsFilteredEvents()
    {
        // Arrange
        await SeedProductionEventAsync(entityType: "ProductionOrder", entityId: 1).ConfigureAwait(false);
        await SeedProductionEventAsync(entityType: "WorkCenter", entityId: 2).ConfigureAwait(false);
        await SeedProductionEventAsync(entityType: "ProductionOrder", entityId: 3).ConfigureAwait(false);
        SearchProductionEventsRequest request = new() { EntityType = "ProductionOrder" };

        // Act
        Result<PaginatedResponse<ProductionEventDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalCount.Should().Be(2);
    }

    [Test]
    public async Task Search_ByEntityId_ReturnsFilteredEvents()
    {
        // Arrange
        await SeedProductionEventAsync(entityId: 10).ConfigureAwait(false);
        await SeedProductionEventAsync(entityId: 20).ConfigureAwait(false);
        await SeedProductionEventAsync(entityId: 10).ConfigureAwait(false);
        SearchProductionEventsRequest request = new() { EntityId = 10 };

        // Act
        Result<PaginatedResponse<ProductionEventDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalCount.Should().Be(2);
    }

    [Test]
    public async Task Search_ByEventType_ReturnsFilteredEvents()
    {
        // Arrange
        await SeedProductionEventAsync(eventType: "ProductionOrderCreated").ConfigureAwait(false);
        await SeedProductionEventAsync(eventType: "MaterialConsumed").ConfigureAwait(false);
        await SeedProductionEventAsync(eventType: "ProductionOrderCreated").ConfigureAwait(false);
        SearchProductionEventsRequest request = new() { EventType = "ProductionOrderCreated" };

        // Act
        Result<PaginatedResponse<ProductionEventDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalCount.Should().Be(2);
    }

    [Test]
    public async Task Search_OrderByDescending_OccurredAtUtc()
    {
        // Arrange
        DateTime now = DateTime.UtcNow;
        await SeedProductionEventAsync(occurredAtUtc: now.AddDays(-5), entityId: 1).ConfigureAwait(false);
        await SeedProductionEventAsync(occurredAtUtc: now.AddDays(-1), entityId: 2).ConfigureAwait(false);
        await SeedProductionEventAsync(occurredAtUtc: now.AddDays(-3), entityId: 3).ConfigureAwait(false);
        SearchProductionEventsRequest request = new();

        // Act
        Result<PaginatedResponse<ProductionEventDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        IReadOnlyList<ProductionEventDto> items = result.Value!.Items;
        items.Should().HaveCount(3);
        items[0].EntityId.Should().Be(2);
        items[1].EntityId.Should().Be(3);
        items[2].EntityId.Should().Be(1);
    }

    [Test]
    public async Task Search_ByDateRange_ReturnsFilteredEvents()
    {
        // Arrange
        DateTime now = DateTime.UtcNow;
        await SeedProductionEventAsync(occurredAtUtc: now.AddDays(-5)).ConfigureAwait(false);
        await SeedProductionEventAsync(occurredAtUtc: now.AddDays(-1)).ConfigureAwait(false);
        await SeedProductionEventAsync(occurredAtUtc: now.AddDays(-10)).ConfigureAwait(false);
        SearchProductionEventsRequest request = new()
        {
            DateFrom = now.AddDays(-3),
            DateTo = now
        };

        // Act
        Result<PaginatedResponse<ProductionEventDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalCount.Should().Be(1);
    }
}
