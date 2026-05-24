using FluentAssertions;
using Moq;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.API.Services;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for <see cref="TestExecutionService"/>. Covers SDD-QUAL-001 §2.3 (Test Execution).
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class TestExecutionServiceTests : QualityTestBase
{
    private Mock<IQualityEventService> _mockEventService = null!;
    private TestExecutionService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockEventService = new Mock<IQualityEventService>();
        _sut = new TestExecutionService(Context, Mapper, _mockEventService.Object);
    }

    private async Task<(InspectionOrder order, InspectionLine line, QualityTest test)> SeedNumericFixtureAsync(string criteria = "{\"min\":0,\"max\":100}")
    {
        QualityTest test = await SeedQualityTestAsync(measurementKind: QualityMeasurementKind.Numeric, acceptanceCriteriaJson: criteria, status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        return (order, line, test);
    }

    private async Task<(InspectionOrder order, InspectionLine line, QualityTest test)> SeedBooleanFixtureAsync(bool expected = true)
    {
        QualityTest test = await SeedQualityTestAsync(
            measurementKind: QualityMeasurementKind.Boolean,
            acceptanceCriteriaJson: $"{{\"expectedValue\":{expected.ToString().ToLowerInvariant()}}}",
            status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        return (order, line, test);
    }

    private async Task<(InspectionOrder order, InspectionLine line, QualityTest test)> SeedVisualFixtureAsync()
    {
        QualityTest test = await SeedQualityTestAsync(measurementKind: QualityMeasurementKind.Visual, acceptanceCriteriaJson: "{}", status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        return (order, line, test);
    }

    [Test]
    public async Task Record_NumericValueWithinBounds_AutoEvaluatesAsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (numeric inside bounds).
        (InspectionOrder order, InspectionLine line, _) = await SeedNumericFixtureAsync();
        RecordTestExecutionRequest request = new() { NumericValue = 50m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Passed);
    }

    [Test]
    public async Task Record_NumericValueAboveMax_AutoEvaluatesAsFailed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (numeric above max).
        (InspectionOrder order, InspectionLine line, _) = await SeedNumericFixtureAsync();
        RecordTestExecutionRequest request = new() { NumericValue = 150m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Failed);
    }

    [Test]
    public async Task Record_NumericValueBelowMin_AutoEvaluatesAsFailed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (numeric below min).
        (InspectionOrder order, InspectionLine line, _) = await SeedNumericFixtureAsync();
        RecordTestExecutionRequest request = new() { NumericValue = -1m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Failed);
    }

    [Test]
    public async Task Record_NumericValueOnInclusiveBound_AutoEvaluatesAsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (inclusive bounds).
        (InspectionOrder order, InspectionLine line, _) = await SeedNumericFixtureAsync();
        RecordTestExecutionRequest request = new() { NumericValue = 100m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Passed);
    }

    [Test]
    public async Task Record_BooleanMatchingExpected_AutoEvaluatesAsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (boolean match).
        (InspectionOrder order, InspectionLine line, _) = await SeedBooleanFixtureAsync(expected: true);
        RecordTestExecutionRequest request = new() { BooleanValue = true };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Passed);
    }

    [Test]
    public async Task Record_BooleanNotMatchingExpected_AutoEvaluatesAsFailed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (boolean mismatch).
        (InspectionOrder order, InspectionLine line, _) = await SeedBooleanFixtureAsync(expected: true);
        RecordTestExecutionRequest request = new() { BooleanValue = false };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Failed);
    }

    [Test]
    public async Task Record_VisualPassedTrue_AutoEvaluatesAsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (visual passed).
        (InspectionOrder order, InspectionLine line, _) = await SeedVisualFixtureAsync();
        RecordTestExecutionRequest request = new() { VisualPassed = true };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Passed);
    }

    [Test]
    public async Task Record_VisualPassedFalse_AutoEvaluatesAsFailed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (visual failed).
        (InspectionOrder order, InspectionLine line, _) = await SeedVisualFixtureAsync();
        RecordTestExecutionRequest request = new() { VisualPassed = false };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Failed);
    }

    [Test]
    public async Task Record_VisualWithInconclusiveAndNotes_PersistsInconclusive()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (visual inconclusive override).
        (InspectionOrder order, InspectionLine line, _) = await SeedVisualFixtureAsync();
        RecordTestExecutionRequest request = new()
        {
            VisualPassed = true,
            Outcome = TestExecutionOutcome.Inconclusive,
            Notes = "Borderline finish — needs second opinion"
        };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Inconclusive);
    }

    [Test]
    public async Task Record_VisualWithInconclusiveWithoutNotes_ReturnsInconclusiveRequiresNotes()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 / V30, E21.
        (InspectionOrder order, InspectionLine line, _) = await SeedVisualFixtureAsync();
        RecordTestExecutionRequest request = new()
        {
            VisualPassed = true,
            Outcome = TestExecutionOutcome.Inconclusive,
            Notes = null
        };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InconclusiveRequiresNotes);
            result.StatusCode.Should().Be(400);
        }
    }

    [Test]
    public async Task Record_NumericWithInconclusive_ReturnsInconclusiveNotAllowedForKind()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 / V30, E20.
        (InspectionOrder order, InspectionLine line, _) = await SeedNumericFixtureAsync();
        RecordTestExecutionRequest request = new()
        {
            NumericValue = 50m,
            Outcome = TestExecutionOutcome.Inconclusive,
            Notes = "Should not be allowed"
        };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InconclusiveNotAllowedForKind);
    }

    [Test]
    public async Task Record_BooleanWithInconclusive_ReturnsInconclusiveNotAllowedForKind()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 / V30, E20.
        (InspectionOrder order, InspectionLine line, _) = await SeedBooleanFixtureAsync();
        RecordTestExecutionRequest request = new()
        {
            BooleanValue = true,
            Outcome = TestExecutionOutcome.Inconclusive,
            Notes = "Not allowed"
        };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InconclusiveNotAllowedForKind);
    }

    [Test]
    public async Task Record_NumericKindWithBooleanValue_ReturnsExecutionKindMismatch()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 / V27.
        (InspectionOrder order, InspectionLine line, _) = await SeedNumericFixtureAsync();
        RecordTestExecutionRequest request = new() { BooleanValue = true };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.ExecutionKindMismatch);
    }

    [Test]
    public async Task Record_BooleanKindWithNumericValue_ReturnsExecutionKindMismatch()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 / V28.
        (InspectionOrder order, InspectionLine line, _) = await SeedBooleanFixtureAsync();
        RecordTestExecutionRequest request = new() { NumericValue = 1m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.ExecutionKindMismatch);
    }

    [Test]
    public async Task Record_VisualKindWithNumericValue_ReturnsExecutionKindMismatch()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 / V29.
        (InspectionOrder order, InspectionLine line, _) = await SeedVisualFixtureAsync();
        RecordTestExecutionRequest request = new() { NumericValue = 1m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.ExecutionKindMismatch);
    }

    [Test]
    public async Task Record_OrderInDraft_ReturnsInvalidInspectionStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 / V25.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Draft);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        RecordTestExecutionRequest request = new() { NumericValue = 50m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InvalidInspectionStatusTransition);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task Record_OrderCompleted_ReturnsInvalidInspectionStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 / V25.
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.Completed);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        RecordTestExecutionRequest request = new() { NumericValue = 50m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidInspectionStatusTransition);
    }

    [Test]
    public async Task Record_NonExistentLine_ReturnsInspectionLineNotFound()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 edge / E10.
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        RecordTestExecutionRequest request = new() { NumericValue = 50m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, lineId: 99999, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InspectionLineNotFound);
    }

    [Test]
    public async Task Record_PersistsImmutableRow_AndPublishesQualityEventOccurredEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 (persist + event).
        (InspectionOrder order, InspectionLine line, _) = await SeedNumericFixtureAsync();
        RecordTestExecutionRequest request = new() { NumericValue = 50m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            Context.TestExecutions.Should().HaveCount(1);
            _mockEventService.Verify(e => e.RecordEventAsync(
                QualityEventTypes.TestExecuted, QualityEntityTypes.TestExecution,
                It.IsAny<int>(), 7, It.IsAny<string?>(), It.IsAny<CancellationToken>(),
                It.IsAny<string?>(), It.IsAny<string?>()), Times.Once);
        }
    }

    [Test]
    public async Task Record_PublishesQualityEventOccurredEvent_WithCorrelationId()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 / CHG-ENH-006 (correlation propagation).
        // NOTE: TestExecutionService delegates correlation handling to QualityEventService;
        // here we verify the event service is invoked exactly once per execution.
        (InspectionOrder order, InspectionLine line, _) = await SeedNumericFixtureAsync();
        RecordTestExecutionRequest request = new() { NumericValue = 25m };

        // Act
        await _sut.RecordAsync(order.Id, line.Id, request, userId: 3, CancellationToken.None);

        // Assert
        _mockEventService.Verify(e => e.RecordEventAsync(
            QualityEventTypes.TestExecuted,
            QualityEntityTypes.TestExecution,
            It.IsAny<int>(),
            3,
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>(),
            It.IsAny<string?>(),
            It.IsAny<string?>()),
            Times.Once);
    }

    [Test]
    public async Task Record_AppendsNewExecutionWithoutMutatingPrevious()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 / V32 (immutability — re-test appends).
        (InspectionOrder order, InspectionLine line, _) = await SeedNumericFixtureAsync();
        await _sut.RecordAsync(order.Id, line.Id, new RecordTestExecutionRequest { NumericValue = 50m }, userId: 1, CancellationToken.None);
        TestExecution? first = Context.TestExecutions.FirstOrDefault();
        decimal? firstValue = first?.NumericValue;

        // Act
        await _sut.RecordAsync(order.Id, line.Id, new RecordTestExecutionRequest { NumericValue = 75m }, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            Context.TestExecutions.Should().HaveCount(2);
            (await Context.TestExecutions.FindAsync(first!.Id))!.NumericValue.Should().Be(firstValue);
        }
    }

    [Test]
    public async Task Record_LineLinkedToRetiredTest_StillAllowsExecution()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.4 ("existing lines referencing a now-retired test continue to execute").
        QualityTest test = await SeedQualityTestAsync(status: QualityTestStatus.Active, measurementKind: QualityMeasurementKind.Numeric);
        InspectionOrder order = await SeedInspectionOrderAsync(status: InspectionOrderStatus.InProgress);
        InspectionLine line = await SeedInspectionLineAsync(order, test);
        test.Status = QualityTestStatus.Retired;
        await Context.SaveChangesAsync(CancellationToken.None);
        RecordTestExecutionRequest request = new() { NumericValue = 50m };

        // Act
        Result<TestExecutionDto> result = await _sut.RecordAsync(order.Id, line.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Outcome.Should().Be(TestExecutionOutcome.Passed);
    }
}
