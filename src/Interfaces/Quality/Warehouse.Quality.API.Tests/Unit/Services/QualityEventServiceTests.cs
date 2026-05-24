using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Services;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for <see cref="QualityEventService"/>. Covers SDD-QUAL-001 §2.5 / §2.7.5.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class QualityEventServiceTests : QualityTestBase
{
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private Mock<ILogger<QualityEventService>> _mockLogger = null!;
    private QualityEventService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();
        _mockLogger = new Mock<ILogger<QualityEventService>>();
        _mockCorrelationIdAccessor.SetupGet(c => c.CorrelationId).Returns("corr-abc-123");

        _sut = new QualityEventService(
            Context, Mapper,
            _mockPublishEndpoint.Object,
            _mockCorrelationIdAccessor.Object,
            _mockLogger.Object);
    }

    [Test]
    public async Task RecordEventAsync_ValidEvent_PersistsRowAndPublishesQualityEventOccurredEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5.

        // Act
        await _sut.RecordEventAsync(
            QualityEventTypes.InspectionOrderCreated,
            QualityEntityTypes.InspectionOrder,
            entityId: 1, userId: 7, payload: null,
            CancellationToken.None,
            inspectionOrderNumber: "QI-20260523-0001");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            Context.QualityEvents.Should().HaveCount(1);
            _mockPublishEndpoint.Verify(p => p.Publish(
                It.IsAny<QualityEventOccurredEvent>(),
                It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }

    [Test]
    public async Task RecordEventAsync_PublishesEventWithCorrelationId()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 (correlation propagation).
        QualityEventOccurredEvent? captured = null;
        _mockPublishEndpoint
            .Setup(p => p.Publish(It.IsAny<QualityEventOccurredEvent>(), It.IsAny<CancellationToken>()))
            .Callback<QualityEventOccurredEvent, CancellationToken>((e, _) => captured = e)
            .Returns(Task.CompletedTask);

        // Act
        await _sut.RecordEventAsync(
            QualityEventTypes.QualityTestCreated,
            QualityEntityTypes.QualityTest,
            entityId: 2, userId: 1, payload: null,
            CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            captured.Should().NotBeNull();
            captured!.CorrelationId.Should().Be("corr-abc-123");
        }
    }

    [Test]
    public async Task RecordEventAsync_DenormalizesInspectionOrderNumberAndTestCode()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 (denormalized columns).

        // Act
        await _sut.RecordEventAsync(
            QualityEventTypes.TestExecuted,
            QualityEntityTypes.TestExecution,
            entityId: 5, userId: 3, payload: null,
            CancellationToken.None,
            inspectionOrderNumber: "QI-20260523-0001",
            qualityTestCode: "QT-001");

        // Assert
        QualityEvent persisted = (await Context.QualityEvents.FirstAsync(CancellationToken.None));
        using (new FluentAssertions.Execution.AssertionScope())
        {
            persisted.InspectionOrderNumber.Should().Be("QI-20260523-0001");
            persisted.QualityTestCode.Should().Be("QT-001");
        }
    }

    [Test]
    public async Task Search_ByEventType_ReturnsMatchingEvents()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 (filter by event type).
        await _sut.RecordEventAsync(QualityEventTypes.QualityTestCreated, QualityEntityTypes.QualityTest, 1, 1, null, CancellationToken.None);
        await _sut.RecordEventAsync(QualityEventTypes.TestExecuted, QualityEntityTypes.TestExecution, 2, 1, null, CancellationToken.None);
        SearchQualityEventsRequest request = new() { EventType = QualityEventTypes.TestExecuted };

        // Act
        Result<PaginatedResponse<QualityEventDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Items.Should().HaveCount(1);
            result.Value.Items[0].EventType.Should().Be(QualityEventTypes.TestExecuted);
        }
    }

    [Test]
    public async Task Search_ByEntityTypeAndId_ReturnsMatchingEvents()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 (filter by entity type + id).
        await _sut.RecordEventAsync(QualityEventTypes.InspectionOrderStarted, QualityEntityTypes.InspectionOrder, 1, 1, null, CancellationToken.None);
        await _sut.RecordEventAsync(QualityEventTypes.InspectionOrderStarted, QualityEntityTypes.InspectionOrder, 2, 1, null, CancellationToken.None);
        SearchQualityEventsRequest request = new()
        {
            EntityType = QualityEntityTypes.InspectionOrder,
            EntityId = 2
        };

        // Act
        Result<PaginatedResponse<QualityEventDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Should().HaveCount(1);
    }

    [Test]
    public async Task Search_ByDateRange_ReturnsMatchingEvents()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 (date range filter).
        await _sut.RecordEventAsync(QualityEventTypes.QualityTestCreated, QualityEntityTypes.QualityTest, 1, 1, null, CancellationToken.None);
        QualityEvent stale = await Context.QualityEvents.FirstAsync(CancellationToken.None);
        stale.OccurredAtUtc = DateTime.UtcNow.AddDays(-10);
        await _sut.RecordEventAsync(QualityEventTypes.QualityTestUpdated, QualityEntityTypes.QualityTest, 1, 1, null, CancellationToken.None);
        await Context.SaveChangesAsync(CancellationToken.None);
        SearchQualityEventsRequest request = new()
        {
            DateFrom = DateTime.UtcNow.AddDays(-1)
        };

        // Act
        Result<PaginatedResponse<QualityEventDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Should().HaveCount(1);
    }

    [Test]
    public async Task Search_ByInspectionOrderNumber_ReturnsMatchingEvents()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 (denormalized search).
        await _sut.RecordEventAsync(QualityEventTypes.InspectionOrderStarted, QualityEntityTypes.InspectionOrder, 1, 1, null, CancellationToken.None, inspectionOrderNumber: "QI-X");
        await _sut.RecordEventAsync(QualityEventTypes.InspectionOrderStarted, QualityEntityTypes.InspectionOrder, 2, 1, null, CancellationToken.None, inspectionOrderNumber: "QI-Y");
        SearchQualityEventsRequest request = new() { InspectionOrderNumber = "QI-X" };

        // Act
        Result<PaginatedResponse<QualityEventDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Should().HaveCount(1);
        result.Value.Items[0].InspectionOrderNumber.Should().Be("QI-X");
    }

    [Test]
    public async Task Search_DefaultSort_SortsByOccurredAtDescending()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 (default sort).
        await _sut.RecordEventAsync(QualityEventTypes.QualityTestCreated, QualityEntityTypes.QualityTest, 1, 1, null, CancellationToken.None);
        QualityEvent first = await Context.QualityEvents.FirstAsync(CancellationToken.None);
        first.OccurredAtUtc = DateTime.UtcNow.AddDays(-1);
        await _sut.RecordEventAsync(QualityEventTypes.QualityTestUpdated, QualityEntityTypes.QualityTest, 2, 1, null, CancellationToken.None);
        QualityEvent second = await Context.QualityEvents.FirstAsync(e => e.EntityId == 2, CancellationToken.None);
        second.OccurredAtUtc = DateTime.UtcNow;
        await Context.SaveChangesAsync(CancellationToken.None);

        // Act
        Result<PaginatedResponse<QualityEventDto>> result = await _sut.SearchAsync(new SearchQualityEventsRequest(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Select(i => i.EntityId).Should().ContainInOrder(2, 1);
    }
}
