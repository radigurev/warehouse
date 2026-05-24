using FluentAssertions;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Evaluation;

namespace Warehouse.Quality.API.Tests.Unit.Evaluation;

/// <summary>
/// Unit tests for <see cref="AcceptanceCriteriaEvaluator"/>. Covers SDD-QUAL-001 §2.1.2 / §2.3.2
/// auto-evaluation logic for the three measurement kinds.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class AcceptanceCriteriaEvaluatorTests
{
    [Test]
    public void TryValidateCriteria_NumericWithMinAndMax_ReturnsTrue()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (numeric happy path).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Numeric, "{\"min\":0,\"max\":10}", out string? error);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            ok.Should().BeTrue();
            error.Should().BeNull();
        }
    }

    [Test]
    public void TryValidateCriteria_NumericWithNeitherBound_ReturnsFalse()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (numeric requires min or max).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Numeric, "{}", out string? error);

        // Assert
        ok.Should().BeFalse();
        error.Should().NotBeNullOrEmpty();
    }

    [Test]
    public void TryValidateCriteria_NumericMinGreaterThanMax_ReturnsFalse()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (min <= max).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Numeric, "{\"min\":10,\"max\":5}", out string? error);

        // Assert
        ok.Should().BeFalse();
        error.Should().Contain("min <= max");
    }

    [Test]
    public void TryValidateCriteria_NumericTargetOutsideBounds_ReturnsFalse()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (target within bounds).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Numeric, "{\"min\":0,\"max\":10,\"target\":50}", out string? error);

        // Assert
        ok.Should().BeFalse();
        error.Should().Contain("target");
    }

    [Test]
    public void TryValidateCriteria_NumericDecimalPlacesOutOfRange_ReturnsFalse()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (decimalPlaces 0..6).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Numeric, "{\"min\":0,\"max\":10,\"decimalPlaces\":9}", out string? error);

        // Assert
        ok.Should().BeFalse();
        error.Should().Contain("decimalPlaces");
    }

    [Test]
    public void TryValidateCriteria_BooleanWithExpectedValue_ReturnsTrue()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (boolean happy path).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Boolean, "{\"expectedValue\":true}", out string? error);

        // Assert
        ok.Should().BeTrue();
        error.Should().BeNull();
    }

    [Test]
    public void TryValidateCriteria_BooleanWithoutExpectedValue_ReturnsFalse()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (boolean missing expectedValue).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Boolean, "{}", out string? error);

        // Assert
        ok.Should().BeFalse();
        error.Should().Contain("expectedValue");
    }

    [Test]
    public void TryValidateCriteria_VisualWithEmptyObject_ReturnsTrue()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (visual must be {}).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Visual, "{}", out string? _);

        // Assert
        ok.Should().BeTrue();
    }

    [Test]
    public void TryValidateCriteria_VisualWithExtraKey_ReturnsFalse()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (visual rejects non-empty).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Visual, "{\"k\":1}", out string? _);

        // Assert
        ok.Should().BeFalse();
    }

    [Test]
    public void TryValidateCriteria_InvalidJson_ReturnsFalse()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 (malformed JSON).

        // Act
        bool ok = AcceptanceCriteriaEvaluator.TryValidateCriteria(
            QualityMeasurementKind.Numeric, "{not-json", out string? error);

        // Assert
        ok.Should().BeFalse();
        error.Should().Contain("JSON");
    }

    [Test]
    public void EvaluateNumeric_ValueWithinBounds_ReturnsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.

        // Act
        string outcome = AcceptanceCriteriaEvaluator.EvaluateNumeric(50m, "{\"min\":0,\"max\":100}");

        // Assert
        outcome.Should().Be(TestExecutionOutcome.Passed);
    }

    [Test]
    public void EvaluateNumeric_ValueAtMin_ReturnsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (inclusive lower).

        // Act
        string outcome = AcceptanceCriteriaEvaluator.EvaluateNumeric(0m, "{\"min\":0,\"max\":100}");

        // Assert
        outcome.Should().Be(TestExecutionOutcome.Passed);
    }

    [Test]
    public void EvaluateNumeric_ValueAtMax_ReturnsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 (inclusive upper).

        // Act
        string outcome = AcceptanceCriteriaEvaluator.EvaluateNumeric(100m, "{\"min\":0,\"max\":100}");

        // Assert
        outcome.Should().Be(TestExecutionOutcome.Passed);
    }

    [Test]
    public void EvaluateNumeric_ValueBelowMin_ReturnsFailed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.

        // Act
        string outcome = AcceptanceCriteriaEvaluator.EvaluateNumeric(-1m, "{\"min\":0,\"max\":100}");

        // Assert
        outcome.Should().Be(TestExecutionOutcome.Failed);
    }

    [Test]
    public void EvaluateNumeric_ValueAboveMax_ReturnsFailed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.

        // Act
        string outcome = AcceptanceCriteriaEvaluator.EvaluateNumeric(101m, "{\"min\":0,\"max\":100}");

        // Assert
        outcome.Should().Be(TestExecutionOutcome.Failed);
    }

    [Test]
    public void EvaluateBoolean_Matching_ReturnsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.

        // Act
        string outcome = AcceptanceCriteriaEvaluator.EvaluateBoolean(true, "{\"expectedValue\":true}");

        // Assert
        outcome.Should().Be(TestExecutionOutcome.Passed);
    }

    [Test]
    public void EvaluateBoolean_NotMatching_ReturnsFailed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.

        // Act
        string outcome = AcceptanceCriteriaEvaluator.EvaluateBoolean(false, "{\"expectedValue\":true}");

        // Assert
        outcome.Should().Be(TestExecutionOutcome.Failed);
    }

    [Test]
    public void EvaluateVisual_PassedTrue_ReturnsPassed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.

        // Act
        string outcome = AcceptanceCriteriaEvaluator.EvaluateVisual(true);

        // Assert
        outcome.Should().Be(TestExecutionOutcome.Passed);
    }

    [Test]
    public void EvaluateVisual_PassedFalse_ReturnsFailed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.

        // Act
        string outcome = AcceptanceCriteriaEvaluator.EvaluateVisual(false);

        // Assert
        outcome.Should().Be(TestExecutionOutcome.Failed);
    }

    [Test]
    public void EmptyPayloadForKind_AnyKind_ReturnsEmptyObject()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.5 (new version resets criteria).

        // Act
        string payload = AcceptanceCriteriaEvaluator.EmptyPayloadForKind(QualityMeasurementKind.Numeric);

        // Assert
        payload.Should().Be("{}");
    }
}
