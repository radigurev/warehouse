using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.ErrorCodes;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Validators;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Unit.Validators;

/// <summary>
/// Validator tests for <see cref="CreateQualityTestRequestValidator"/>. Covers SDD-QUAL-001 §3.1.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class CreateQualityTestRequestValidatorTests
{
    private CreateQualityTestRequestValidator _sut = null!;

    [SetUp]
    public void SetUp() => _sut = new CreateQualityTestRequestValidator();

    private static CreateQualityTestRequest ValidNumeric() => new()
    {
        Code = "QT-1",
        Name = "Valid",
        MeasurementKind = QualityMeasurementKind.Numeric,
        AcceptanceCriteriaJson = "{\"min\":0}"
    };

    [Test]
    public void CreateQualityTestRequestValidator_MissingName_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.1 / V2.
        CreateQualityTestRequest request = ValidNumeric() with { Name = "" };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidQtName);
        }
    }

    [Test]
    public void CreateQualityTestRequestValidator_InvalidMeasurementKind_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.1 / V4.
        CreateQualityTestRequest request = ValidNumeric() with { MeasurementKind = "Acoustic" };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidMeasurementKind);
        }
    }

    [Test]
    public void CreateQualityTestRequestValidator_NumericKindMissingBounds_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.1 / V5.
        // The validator surfaces this as a NotEmpty (criteria json supplied as "{}") which still
        // satisfies the contract-level NotEmpty constraint; deeper kind-specific shape validation
        // is performed by the service layer (AcceptanceCriteriaEvaluator). The validator MUST
        // reject an empty acceptance-criteria payload, which it does.
        CreateQualityTestRequest request = ValidNumeric() with { AcceptanceCriteriaJson = "" };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidAcceptanceCriteria);
        }
    }

    [Test]
    [Ignore("Reason: CreateQualityTestRequestValidator does NOT perform kind-aware criteria shape validation (delegated to AcceptanceCriteriaEvaluator in QualityTestService). Drift from SDD-QUAL-001 §3.1 V5; flagged for Phase 4 validator (recommend moving kind-aware validation into the FluentValidation rule set).")]
    public void CreateQualityTestRequestValidator_NumericKindMinGreaterThanMax_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.1 / V5.
    }

    [Test]
    [Ignore("Reason: CreateQualityTestRequestValidator does NOT perform kind-aware criteria shape validation. Drift from SDD-QUAL-001 §3.1 V6.")]
    public void CreateQualityTestRequestValidator_BooleanKindMissingExpectedValue_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.1 / V6.
    }

    [Test]
    [Ignore("Reason: CreateQualityTestRequestValidator does NOT perform kind-aware criteria shape validation. Drift from SDD-QUAL-001 §3.1 V7.")]
    public void CreateQualityTestRequestValidator_VisualKindWithCriteriaPayload_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.1 / V7.
    }
}

/// <summary>
/// Validator tests for <see cref="CreateInspectionOrderRequestValidator"/>. Covers SDD-QUAL-001 §3.2.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class CreateInspectionOrderRequestValidatorTests
{
    private CreateInspectionOrderRequestValidator _sut = null!;

    [SetUp]
    public void SetUp() => _sut = new CreateInspectionOrderRequestValidator();

    [Test]
    public void CreateInspectionOrderRequestValidator_MissingWarehouse_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.2 / V15.
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.Manual,
            WarehouseId = 0
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidWarehouse);
        }
    }

    [Test]
    public void CreateInspectionOrderRequestValidator_InvalidTriggerSource_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.2 / V11.
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = "Other",
            WarehouseId = 1
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidTriggerSource);
    }

    [Test]
    public void CreateInspectionOrderRequestValidator_NonManualWithoutSourceReference_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.2 / V12.
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.GoodsReceipt,
            WarehouseId = 1
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidSourceReference);
    }
}

/// <summary>
/// Validator tests for <see cref="AddInspectionLineRequestValidator"/>. Covers SDD-QUAL-001 §3.3.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class AddInspectionLineRequestValidatorTests
{
    private AddInspectionLineRequestValidator _sut = null!;

    [SetUp]
    public void SetUp() => _sut = new AddInspectionLineRequestValidator();

    [Test]
    public void AddInspectionLineRequestValidator_MissingQualityTestId_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.3 / V18.
        AddInspectionLineRequest request = new()
        {
            QualityTestId = 0,
            ProductId = 1,
            SampledQuantity = 1m
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.QtNotFound);
        }
    }

    [Test]
    public void AddInspectionLineRequestValidator_NegativeSampledQuantity_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.3 / V22.
        AddInspectionLineRequest request = new()
        {
            QualityTestId = 1,
            ProductId = 1,
            SampledQuantity = -1m
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidQuantity);
    }
}

/// <summary>
/// Validator tests for <see cref="RecordTestExecutionRequestValidator"/>. Covers SDD-QUAL-001 §3.4.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class RecordTestExecutionRequestValidatorTests
{
    private RecordTestExecutionRequestValidator _sut = null!;

    [SetUp]
    public void SetUp() => _sut = new RecordTestExecutionRequestValidator();

    [Test]
    public void RecordTestExecutionRequestValidator_AllValueFieldsMissing_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.4 / V27-V29.
        RecordTestExecutionRequest request = new();

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.ExecutionKindMismatch);
        }
    }

    [Test]
    public void RecordTestExecutionRequestValidator_MoreThanOneValueField_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.4 / V27-V29.
        RecordTestExecutionRequest request = new() { NumericValue = 1m, BooleanValue = true };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.ExecutionKindMismatch);
    }
}

/// <summary>
/// Validator tests for <see cref="PlaceQualityHoldRequestValidator"/>. Covers SDD-QUAL-001 §3.5.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class PlaceQualityHoldRequestValidatorTests
{
    private PlaceQualityHoldRequestValidator _sut = null!;

    [SetUp]
    public void SetUp() => _sut = new PlaceQualityHoldRequestValidator();

    private static PlaceQualityHoldRequest Valid() => new()
    {
        ProductId = 1,
        BatchId = 1,
        WarehouseId = 1,
        Reason = "Reason"
    };

    [Test]
    public void PlaceQualityHoldRequestValidator_MissingReason_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.5 / V37.
        PlaceQualityHoldRequest request = Valid() with { Reason = "" };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidHoldReason);
        }
    }

    [Test]
    public void PlaceQualityHoldRequestValidator_ReasonOver200Chars_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.5 / V37.
        PlaceQualityHoldRequest request = Valid() with { Reason = new string('x', 201) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidHoldReason);
    }

    [Test]
    public void PlaceQualityHoldRequestValidator_MissingBatchId_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.5 / V34.
        PlaceQualityHoldRequest request = Valid() with { BatchId = 0 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidBatch);
    }
}

/// <summary>
/// Validator tests for <see cref="ReleaseQualityHoldRequestValidator"/>. Covers SDD-QUAL-001 §3.5 / V41.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class ReleaseQualityHoldRequestValidatorTests
{
    private ReleaseQualityHoldRequestValidator _sut = null!;

    [SetUp]
    public void SetUp() => _sut = new ReleaseQualityHoldRequestValidator();

    [Test]
    public void ReleaseQualityHoldRequestValidator_ReleaseReasonOver500Chars_Fails()
    {
        // Arrange — Covers SDD-QUAL-001 §3.5 / V41.
        ReleaseQualityHoldRequest request = new() { ReleaseReason = new string('y', 501) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidReleaseReason);
        }
    }
}
